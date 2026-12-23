using TWAIHub.Adapters;
using TWAIHub.Contracts;
using TWAIHub.Core;
using Xunit;

namespace TWAIHub.Tests;

// Tests for the 4 dedicated Total War: Rome II clone modules (Lua pack + C# runtime).
public sealed class Rome2ClonesTests
{
    [Fact]
    public void Rome2ModPackIncludesAllSevenLuaFilesIncludingFourClones()
    {
        var templateDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "game-mods", "rome2"));
        var packPath = Path.Combine(Path.GetTempPath(), $"twaihub-r2v050-{Guid.NewGuid():N}.pack");
        try
        {
            Rome2ModInstaller.BuildPack(templateDir, packPath);
            var (header, entries) = Pfh4PackFile.ReadIndex(packPath);
            Assert.Equal(Pfh4PackType.Mod, header.PackType);
            Assert.Equal(8, entries.Count);

            var paths = entries.Select(e => e.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            Assert.Contains(@"lua_scripts\all_scripted.lua", paths);
            Assert.Contains(@"lua_scripts\twai_rome2_bridge.lua", paths);
            Assert.Contains(@"lua_scripts\twai_r2_planner.lua", paths);
            Assert.Contains(@"lua_scripts\twai_r2_extender.lua", paths);
            Assert.Contains(@"lua_scripts\twai_r2_diplomacy.lua", paths);
            Assert.Contains(@"lua_scripts\twai_r2_console.lua", paths);
            Assert.Contains(@"lua_scripts\twai_r2_battle.lua", paths);
            Assert.Contains(@"twaihub\twai_r2_battle_vm.lua", paths);

            // Overhaul safety: ZERO vanilla header, DB table, or campaign script overrides (DeI / Para Bellum / Radious safe).
            Assert.DoesNotContain(@"lua_scripts\campaign_script_header.lua", paths);
            Assert.DoesNotContain(@"lua_scripts\battle_script_header.lua", paths);
            Assert.DoesNotContain(paths, p => p.StartsWith(@"db\", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(paths, p => p.StartsWith(@"campaigns\", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (File.Exists(packPath)) File.Delete(packPath);
        }
    }

    [Fact]
    public async Task Rome2FourClonesWorkEndToEndWithStateSnapshotPingNotifyAndDiplomacy()
    {
        if (!SqliteMemoryStore.IsAvailable())
        {
            return;
        }

        var dir = Path.Combine(Path.GetTempPath(), $"twaihub-r2clones-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(dir, "data"));
        try
        {
            using var sqlite = new SqliteMemoryStore(Path.Combine(dir, "r2.db"));
            var extender = new Rome2ExtenderBridge(dir);
            var console = new Rome2ConsulConsole(sqlite, extender);

            // Simulate Lua clone #1 state snapshot output.
            var stateJson = """
                {
                  "protocolVersion": "1.0",
                  "game": "Rome2",
                  "campaignId": "rome2-empire_divided",
                  "turn": 3,
                  "faction": "3c_palmyra",
                  "treasury": 4200,
                  "regionCount": 3,
                  "armyCount": 2,
                  "regions": ["palmyra", "damascus", "antioch"],
                  "wars": ["3c_sassanid"]
                }
                """;
            await File.WriteAllTextAsync(extender.Writer.StatePath, stateJson);

            var snap = Rome2SpatialAndPlanner.ReadStateSnapshot(extender.Writer.StatePath);
            Assert.NotNull(snap);
            var plan = Rome2SpatialAndPlanner.CreateCampaignPlan(snap!, ContentLanguage.Es, DateTimeOffset.UtcNow);
            Assert.Equal("rome2-empire_divided", plan.CampaignId);
            Assert.Contains("3c_sassanid", string.Join(' ', plan.Milestones));

            // Clone #4 console: r2state, ping, snapshot, notify + block raw eval.
            var stateRes = await console.ExecuteAsync("r2state", "rome2-empire_divided", ContentLanguage.Es);
            Assert.True(stateRes.Success);
            Assert.Contains("palmyra", stateRes.Output);
            Assert.Contains("3c_sassanid", stateRes.Output);

            Assert.True((await console.ExecuteAsync("ping 3c_palmyra", "rome2-empire_divided", ContentLanguage.En)).Success);
            Assert.True((await console.ExecuteAsync("snapshot 3c_palmyra", "rome2-empire_divided", ContentLanguage.En)).Success);
            Assert.True((await console.ExecuteAsync("notify Legion ready", "rome2-empire_divided", ContentLanguage.En)).Success);
            Assert.False((await console.ExecuteAsync("loadstring('x')", "rome2-empire_divided", ContentLanguage.En)).Success);

            var cmds = await File.ReadAllLinesAsync(extender.Writer.CommandsPath);
            Assert.Equal(3, cmds.Length);
            Assert.Contains("|ping|", cmds[0]);
            Assert.Contains("|snapshot|", cmds[1]);
            Assert.Contains("|notify|", cmds[2]);

            // Clone #3 living diplomacy resolves real soul.md leader name and breaks active promises on war.
            var living = new Rome2LivingDiplomacy(sqlite);
            Assert.Contains("Zenobia", living.ResolveLeaderDisplay("3c_palmyra", ContentLanguage.Es));
            sqlite.SavePromise(new DiplomaticPromise(
                "r2-p1", GameId.Rome2, "rome2-empire_divided", "3c_sassanid", "3c_palmyra",
                PromiseKind.Peace, 1, 8, PromiseStatus.Active, "Truce", DateTimeOffset.UtcNow));
            var warEvent = new BridgeRequest(
                BridgeProtocol.CurrentVersion, "r2-ev-war", GameId.Rome2, "rome2-empire_divided",
                3, false, BridgeRequestKind.EventDialogue, "3c_sassanid", "3c_palmyra",
                "War declared", "War declared between 3c_sassanid and 3c_palmyra.", null,
                ["none"], 200, ContentLanguage.Es);
            var msg = living.RecordCampaignEventDispatch(warEvent, null, ContentLanguage.Es);
            Assert.Equal(InboxMessageKind.Warning, msg.Kind);
            Assert.Contains("Zenobia", msg.Body);
            Assert.Equal(PromiseStatus.Broken, sqlite.GetPromises(GameId.Rome2, "rome2-empire_divided").Single().Status);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
