using System.Net;
using System.Text;
using TWAIHub.Contracts;
using TWAIHub.Providers;
using Xunit;

namespace TWAIHub.Tests;

public sealed class ProviderContractTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return responder(request, cancellationToken);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Sse(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/event-stream") };

    [Fact]
    public async Task OllamaDiscoversModelsGeneratesAndStreams()
    {
        var call = 0;
        var handler = new StubHandler((req, _) =>
        {
            call++;
            if (req.Method == HttpMethod.Get && req.RequestUri!.AbsolutePath.EndsWith("/models", StringComparison.Ordinal))
            {
                return Task.FromResult(Json(HttpStatusCode.OK, "{\"data\":[{\"id\":\"llama3.1\"}]}"));
            }

            if (call == 2)
            {
                return Task.FromResult(Json(HttpStatusCode.OK, "{\"model\":\"llama3.1\",\"choices\":[{\"message\":{\"content\":\"Saludos\"}}]}"));
            }

            return Task.FromResult(Sse("data: {\"choices\":[{\"delta\":{\"content\":\"Hola \"}}]}\n\ndata: {\"choices\":[{\"delta\":{\"content\":\"Emperador\"}}]}\n\ndata: [DONE]\n\n"));
        });

        using var http = new HttpClient(handler);
        var ollama = new OpenAiCompatibleProvider("ollama", EnvironmentKind.Local, ProviderFactory.OllamaDefaultUrl, http);

        var models = await ollama.GetModelsAsync(CancellationToken.None);
        Assert.Equal("llama3.1", Assert.Single(models).Id);

        var response = await ollama.GenerateAsync(new Generation("llama3.1", "Hola", 100), CancellationToken.None);
        Assert.Equal("Saludos", response.Text);
        // Preserves null usage when provider does not report it.
        Assert.Null(response.Usage.InputTokens);
        Assert.Null(response.Usage.OutputTokens);

        var sb = new StringBuilder();
        await foreach (var chunk in ollama.StreamAsync(new Generation("llama3.1", "Hola", 100), CancellationToken.None))
        {
            sb.Append(chunk.Text);
        }

        Assert.Equal("Hola Emperador", sb.ToString());
    }

    [Fact]
    public async Task OpenAiReportsMissingKeyAndRedactsUnauthorizedErrors()
    {
        const string fakeKey = "sk-test-secret-value-1234567890";
        var handler = new StubHandler((_, _) =>
            Task.FromResult(Json(HttpStatusCode.Unauthorized, $"{{\"error\":\"Invalid key {fakeKey}\"}}")));
        using var http = new HttpClient(handler);

        var emptyStore = new InMemoryApiKeyStore();
        var missingKeyProvider = new OpenAiCompatibleProvider("openai", EnvironmentKind.Cloud, ProviderFactory.OpenAiDefaultUrl, http, emptyStore, requireApiKey: true);
        var missingHealth = await missingKeyProvider.CheckHealthAsync(CancellationToken.None);
        Assert.False(missingHealth.Ready);
        Assert.Equal("MISSING_API_KEY", missingHealth.ErrorCode);

        var store = new InMemoryApiKeyStore();
        store.SetKey("openai", fakeKey);
        var openAi = new OpenAiCompatibleProvider("openai", EnvironmentKind.Cloud, ProviderFactory.OpenAiDefaultUrl, http, store, requireApiKey: true);
        var ex = await Assert.ThrowsAsync<ProviderHttpException>(() =>
            openAi.GenerateAsync(new Generation("gpt-4o-mini", "ping", 16), CancellationToken.None));

        Assert.Equal("UNAUTHORIZED", ex.ErrorCode);
        Assert.DoesNotContain(fakeKey, ex.Message);
        Assert.Contains("[REDACTED]", ex.Message);
    }

    [Fact]
    public async Task GeminiUsesHeaderAuthAndParsesGenerateAndStream()
    {
        var calls = 0;
        var handler = new StubHandler((req, _) =>
        {
            calls++;
            Assert.True(req.Headers.Contains("x-goog-api-key"));
            Assert.DoesNotContain("key=", req.RequestUri!.Query);

            if (calls == 1)
            {
                return Task.FromResult(Json(HttpStatusCode.OK,
                    "{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Pax Romana\"}]}}],\"usageMetadata\":{\"promptTokenCount\":12,\"candidatesTokenCount\":4}}"));
            }

            return Task.FromResult(Sse(
                "data: {\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Ave \"}]}}]}\n\n" +
                "data: {\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Caesar\"}]}}],\"usageMetadata\":{\"promptTokenCount\":10,\"candidatesTokenCount\":3}}\n\n"));
        });

        using var http = new HttpClient(handler);
        var keys = new InMemoryApiKeyStore();
        keys.SetKey("gemini", "AIzaTestFakeKey12345678901234567");
        var gemini = new GeminiProvider(http, keys);

        var res = await gemini.GenerateAsync(new Generation("gemini-2.5-flash", "Salve", 64), CancellationToken.None);
        Assert.Equal("Pax Romana", res.Text);
        Assert.Equal(12, res.Usage.InputTokens);
        Assert.Equal(4, res.Usage.OutputTokens);

        var sb = new StringBuilder();
        Usage? finalUsage = null;
        await foreach (var chunk in gemini.StreamAsync(new Generation("gemini-2.5-flash", "Salve", 64), CancellationToken.None))
        {
            sb.Append(chunk.Text);
            if (chunk.FinalUsage is not null)
            {
                finalUsage = chunk.FinalUsage;
            }
        }

        Assert.Equal("Ave Caesar", sb.ToString());
        Assert.Equal(3, finalUsage?.OutputTokens);
    }

    [Fact]
    public async Task AnthropicUsesNativeHeadersAndHandlesRateLimitAndStream()
    {
        var calls = 0;
        var handler = new StubHandler((req, _) =>
        {
            calls++;
            Assert.True(req.Headers.Contains("x-api-key"));
            Assert.Equal(AnthropicProvider.ApiVersion, req.Headers.GetValues("anthropic-version").Single());

            if (calls == 1)
            {
                return Task.FromResult(Json(HttpStatusCode.TooManyRequests, "{\"error\":\"rate limit\"}"));
            }

            if (calls == 2)
            {
                return Task.FromResult(Json(HttpStatusCode.OK,
                    "{\"model\":\"claude-sonnet\",\"content\":[{\"type\":\"text\",\"text\":\"Acuerdo sellado\"}],\"usage\":{\"input_tokens\":20,\"output_tokens\":5}}"));
            }

            return Task.FromResult(Sse(
                "data: {\"type\":\"message_start\",\"message\":{\"usage\":{\"input_tokens\":8}}}\n\n" +
                "data: {\"type\":\"content_block_delta\",\"delta\":{\"text\":\"Honor \"}}\n\n" +
                "data: {\"type\":\"content_block_delta\",\"delta\":{\"text\":\"en batalla\"}}\n\n" +
                "data: {\"type\":\"message_delta\",\"usage\":{\"output_tokens\":4}}\n\n"));
        });

        using var http = new HttpClient(handler);
        var keys = new InMemoryApiKeyStore();
        keys.SetKey("anthropic", "sk-ant-test-fake-1234567890");
        var anthropic = new AnthropicProvider(http, keys);

        var ex = await Assert.ThrowsAsync<ProviderHttpException>(() =>
            anthropic.GenerateAsync(new Generation("claude-sonnet", "Hola", 64), CancellationToken.None));
        Assert.Equal("RATE_LIMITED", ex.ErrorCode);

        var res = await anthropic.GenerateAsync(new Generation("claude-sonnet", "Hola", 64), CancellationToken.None);
        Assert.Equal("Acuerdo sellado", res.Text);
        Assert.Equal(20, res.Usage.InputTokens);
        Assert.Equal(5, res.Usage.OutputTokens);

        var sb = new StringBuilder();
        Usage? finalUsage = null;
        await foreach (var chunk in anthropic.StreamAsync(new Generation("claude-sonnet", "Hola", 64), CancellationToken.None))
        {
            sb.Append(chunk.Text);
            if (chunk.FinalUsage is not null)
            {
                finalUsage = chunk.FinalUsage;
            }
        }

        Assert.Equal("Honor en batalla", sb.ToString());
        Assert.Equal(8, finalUsage?.InputTokens);
        Assert.Equal(4, finalUsage?.OutputTokens);
    }

    [Fact]
    public async Task LmStudioHandlesHttp500AndMalformedSseGracefully()
    {
        var call = 0;
        var handler = new StubHandler((_, _) =>
        {
            call++;
            return call == 1
                ? Task.FromResult(Json(HttpStatusCode.InternalServerError, "{\"error\":\"boom\"}"))
                : Task.FromResult(Sse("data: {not-json}\n\n"));
        });

        using var http = new HttpClient(handler);
        var lmStudio = new OpenAiCompatibleProvider("lmstudio", EnvironmentKind.Local, ProviderFactory.LmStudioDefaultUrl, http);

        var httpEx = await Assert.ThrowsAsync<ProviderHttpException>(() =>
            lmStudio.GenerateAsync(new Generation("local-model", "hola", 32), CancellationToken.None));
        Assert.Equal("HTTP_500", httpEx.ErrorCode);

        await Assert.ThrowsAsync<InvalidDataException>(async () =>
        {
            await foreach (var _ in lmStudio.StreamAsync(new Generation("local-model", "hola", 32), CancellationToken.None))
            {
            }
        });
    }
}
