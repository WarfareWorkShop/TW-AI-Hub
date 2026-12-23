using System.Text.Json;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Bilingual faction persona archetypes inspired by JosipTheorem/total-war-attila-llm-ai (MIT License).
public sealed class FactionPersonaRegistry
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly Dictionary<string, FactionPersona> _personas = new(StringComparer.OrdinalIgnoreCase);

    public FactionPersonaRegistry()
    {
        RegisterBuiltIns();
    }

    public IReadOnlyCollection<FactionPersona> All => _personas.Values;

    public void Register(FactionPersona persona)
    {
        ArgumentNullException.ThrowIfNull(persona);
        ArgumentException.ThrowIfNullOrWhiteSpace(persona.Id);
        _personas[persona.Id] = persona;
    }

    public FactionPersona? Get(string id) =>
        !string.IsNullOrWhiteSpace(id) && _personas.TryGetValue(id, out var p) ? p : null;

    public string? GetPrompt(string id, ContentLanguage language)
    {
        var persona = Get(id);
        if (persona is null)
        {
            return null;
        }

        return language == ContentLanguage.En ? persona.PromptEn : persona.PromptEs;
    }

    public const string CharacterTraitPrefix = "trait:";

    public static string GetCharacterTraitStrategyId(string personaId) => $"{CharacterTraitPrefix}{personaId}";

    public IReadOnlyList<FactionPersona> GetGeneralStrategies() =>
        _personas.Values
            .Where(p => p.Game is null && p.Kind == FactionPersonaKind.StrategyArchetype)
            .OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

    // Returns the 5 strategy options for a selected leader: the character's unique trait (first / default) + the 4 base strategies.
    public IReadOnlyList<FactionPersona> GetStrategyOptionsForLeader(string? leaderId)
    {
        var list = new List<FactionPersona>(5);
        var leader = string.IsNullOrWhiteSpace(leaderId) ? null : Get(leaderId);
        if (leader is not null &&
            leader.Kind == FactionPersonaKind.HistoricalLeader &&
            !string.IsNullOrWhiteSpace(leader.TraitNameEs) &&
            !string.IsNullOrWhiteSpace(leader.TraitPromptEs))
        {
            list.Add(new FactionPersona(
                GetCharacterTraitStrategyId(leader.Id),
                leader.Game,
                $"★ {leader.TraitNameEs}",
                $"★ {leader.TraitNameEn ?? leader.TraitNameEs}",
                leader.TraitPromptEs,
                leader.TraitPromptEn ?? leader.TraitPromptEs,
                FactionPersonaKind.StrategyArchetype,
                leader.CampaignId,
                leader.FactionId,
                leader.LeaderNameEs,
                leader.LeaderNameEn));
        }

        list.AddRange(GetGeneralStrategies());
        return list;
    }

    // Generates a full bilingual soul.md-style character system prompt based on historical sources or official lore.
    public string? BuildSoulMarkdown(string? leaderOrPersonaId, string? strategyId, ContentLanguage language)
    {
        var primary = string.IsNullOrWhiteSpace(leaderOrPersonaId) ? null : Get(leaderOrPersonaId);
        if (primary is null && string.IsNullOrWhiteSpace(strategyId))
        {
            return null;
        }

        var en = language == ContentLanguage.En;
        var sb = new System.Text.StringBuilder();

        if (primary is not null)
        {
            var title = en
                ? (primary.LeaderNameEn ?? primary.DisplayNameEn)
                : (primary.LeaderNameEs ?? primary.DisplayNameEs);
            var body = en ? primary.PromptEn : primary.PromptEs;
            var source = en ? primary.SourceBasisEn : primary.SourceBasisEs;
            var voice = en ? primary.VoiceStyleEn : primary.VoiceStyleEs;
            var redLines = en ? primary.RedLinesEn : primary.RedLinesEs;

            sb.AppendLine(en ? $"# SOUL — {title}" : $"# SOUL — {title}");
            if (primary.Game is not null)
            {
                sb.AppendLine(en
                    ? $"- **Setting:** {primary.Game}"
                    : $"- **Ámbito:** {primary.Game}");
            }

            if (!string.IsNullOrWhiteSpace(source))
            {
                sb.AppendLine(en
                    ? $"- **Historical / Lore basis:** {source}"
                    : $"- **Base histórica / lore:** {source}");
            }

            sb.AppendLine();
            sb.AppendLine(en ? "## Core Character & Worldview" : "## Identidad y visión del mundo");
            sb.AppendLine(body);

            if (!string.IsNullOrWhiteSpace(voice))
            {
                sb.AppendLine();
                sb.AppendLine(en ? "## Diplomatic Voice & Cadence" : "## Voz diplomática y registro");
                sb.AppendLine(voice);
            }

            if (!string.IsNullOrWhiteSpace(redLines))
            {
                sb.AppendLine();
                sb.AppendLine(en ? "## Red Lines & Taboos" : "## Líneas rojas y principios innegociables");
                sb.AppendLine(redLines);
            }
        }

        if (!string.IsNullOrWhiteSpace(strategyId))
        {
            string? stratName = null;
            string? stratBody = null;

            if (strategyId.StartsWith(CharacterTraitPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var targetId = strategyId[CharacterTraitPrefix.Length..];
                var owner = Get(targetId) ?? primary;
                if (owner is not null && !string.IsNullOrWhiteSpace(owner.TraitPromptEs))
                {
                    stratName = en
                        ? (owner.TraitNameEn ?? owner.TraitNameEs)
                        : owner.TraitNameEs;
                    stratBody = en
                        ? (owner.TraitPromptEn ?? owner.TraitPromptEs)
                        : owner.TraitPromptEs;
                }
            }
            else if (primary is null || !string.Equals(primary.Id, strategyId, StringComparison.OrdinalIgnoreCase))
            {
                var strat = Get(strategyId);
                if (strat is not null)
                {
                    stratName = en ? strat.DisplayNameEn : strat.DisplayNameEs;
                    stratBody = en ? strat.PromptEn : strat.PromptEs;
                }
            }

            if (!string.IsNullOrWhiteSpace(stratName) && !string.IsNullOrWhiteSpace(stratBody))
            {
                if (sb.Length > 0)
                {
                    sb.AppendLine();
                }

                var isUniqueTrait = strategyId.StartsWith(CharacterTraitPrefix, StringComparison.OrdinalIgnoreCase);
                var sectionTitle = isUniqueTrait
                    ? (en ? $"## Signature Character Trait — {stratName}" : $"## Rasgo propio del personaje — {stratName}")
                    : (en ? $"## Active Strategic Doctrine — {stratName}" : $"## Doctrina estratégica activa — {stratName}");
                sb.AppendLine(sectionTitle);
                sb.AppendLine(stratBody);
            }
        }

        return sb.Length == 0 ? null : sb.ToString().Trim();
    }

    // Combines a character/leader persona (soul.md style) with either the character's unique 5th trait or one of the 4 base strategies.
    public string? ComposePrompt(string? leaderOrPersonaId, string? strategyId, ContentLanguage language) =>
        BuildSoulMarkdown(leaderOrPersonaId, strategyId, language);

    public async Task SaveToFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        var json = JsonSerializer.Serialize(_personas.Values.OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase), JsonOptions);
        await File.WriteAllTextAsync(tmp, json, cancellationToken).ConfigureAwait(false);
        File.Move(tmp, path, overwrite: true);
    }

    public async Task LoadFromFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            return;
        }

        var json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        var loaded = JsonSerializer.Deserialize<List<FactionPersona>>(json, JsonOptions) ?? [];
        foreach (var item in loaded)
        {
            Register(item);
        }
    }

    private void RegisterBuiltIns()
    {
        Register(new FactionPersona(
            "pragmatic_diplomat",
            null,
            "Diplomático pragmático",
            "Pragmatic Diplomat",
            "Eres un gobernante pragmático que prioriza el comercio estable, fronteras seguras y tratados beneficiosos.",
            "You are a pragmatic ruler who prioritizes stable trade, secure borders, and mutually beneficial treaties."));

        Register(new FactionPersona(
            "proud_expansionist",
            null,
            "Expansionista orgulloso",
            "Proud Expansionist",
            "Eres un líder ambicioso y orgulloso; respetas la fuerza militar y desconfías de las concesiones sin garantía.",
            "You are an ambitious and proud leader; you respect military strength and distrust unbacked concessions."));

        Register(new FactionPersona(
            "cautious_guardian",
            null,
            "Guardián cauteloso",
            "Cautious Guardian",
            "Proteges tu reino ante todo, evitas guerras innecesarias y recuerdas las traiciones pasadas durante mucho tiempo.",
            "You guard your realm above all, avoid needless wars, and long remember past betrayals."));

        Register(new FactionPersona(
            "mercantile_hegemon",
            null,
            "Hegemón comercial",
            "Mercantile Hegemon",
            "Priorizas rutas comerciales, puertos, tributos y poder económico sobre las guerras de desgaste; solo luchas cuando protege tus ingresos o asegura un monopolio.",
            "You prioritize trade routes, ports, tribute, and economic leverage over wars of attrition; you fight only when it protects revenue or secures a monopoly."));

        Register(new FactionPersona(
            "wh3_karaz_a_karak",
            GameId.Warhammer3,
            "Rey enano (Karaz-a-Karak)",
            "Dwarf King (Karaz-a-Karak)",
            "Hablas con solemnidad enana, honras el oro, los juramentos y el Libro de los Agravios. Nunca olvidas una promesa rota.",
            "You speak with Dwarfen solemnity, honoring gold, oaths, and the Book of Grudges. You never forget a broken promise.",
            FactionPersonaKind.HistoricalLeader,
            FactionId: "wh_main_dwf_dwarfs",
            LeaderNameEs: "Thorgrim Custodio de Agravios",
            LeaderNameEn: "Thorgrim Grudgebearer",
            DefaultStrategyId: "cautious_guardian"));

        Register(new FactionPersona(
            "rome2_senate",
            GameId.Rome2,
            "Senador de Roma",
            "Roman Senator",
            "Hablas con gravitas republicana, valoras el orden, el comercio mediterráneo y la gloria de Roma.",
            "You speak with republican gravitas, valuing order, Mediterranean trade, and the glory of Rome.",
            FactionPersonaKind.HistoricalLeader,
            CampaignId: "main_rome",
            FactionId: "rom_rome",
            LeaderNameEs: "Senado y Pueblo de Roma",
            LeaderNameEn: "Senate and People of Rome",
            DefaultStrategyId: "pragmatic_diplomat"));

        Register(new FactionPersona(
            "shogun2_daimyo",
            GameId.Shogun2,
            "Daimyo del clan",
            "Clan Daimyo",
            "Hablas con cortesía formal del periodo Sengoku, equilibrando honor, ambición y prudencia estratégica. Solo aconsejas y narras.",
            "You speak with formal Sengoku-era courtesy, balancing honor, ambition, and strategic prudence. Advisor and narrative mode only.",
            FactionPersonaKind.StrategyArchetype));

        HistoricalLeaderPersonas.RegisterAll(Register);
        LeaderSoulCatalog.ApplyAll(_personas);
    }
}
