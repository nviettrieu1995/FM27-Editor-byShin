using ShinryoOrigin.Core.Memory;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Tests;

[Collection("DesktopGlobalState")]
public class StorageTests
{
    [Fact]
    public void OriginPathsTargetIsolatedDirectory()
    {
        string? prev = OriginPaths.OverrideDataDirectory;
        try
        {
            OriginPaths.OverrideDataDirectory = null;
            string expected = OperatingSystem.IsMacOS()
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "ShinryoFM27-Origin")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShinryoFM27-Origin");
            Assert.Equal(expected, OriginPaths.DataDirectory);
            Assert.Equal(Path.Combine(expected, "tactic-vault.json"), OriginPaths.File("tactic-vault.json"));
            Assert.Equal(Path.Combine(expected, "logs"), OriginPaths.Directory("logs"));
        }
        finally
        {
            OriginPaths.OverrideDataDirectory = prev;
        }
    }

    [Fact]
    public void TacticVaultSupportsOfflineSaveNotesFmfAndDelete()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"shinryo-origin-vault-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var vault = new TacticVault(Path.Combine(dir, "vault.json"));
            byte[] sampleFmf = [0x46, 0x4D, 0x46, 0x27, 0x01];
            string id = vault.SaveTactic("Shinryo", "Milan 3-4-3 Counter", "3-4-3", "FluidCounterAttack", "Fast transitions", "milan343.fmf", sampleFmf);

            var list = vault.List();
            var item = Assert.Single(list);
            Assert.Equal(id, item.Id);
            Assert.Equal("milan343.fmf", item.FmfFileName);
            Assert.Equal(sampleFmf, vault.GetFmfBytes(id));

            vault.AddNote(id, "Shinryo", "Works great away in Europe");
            Assert.Single(vault.List()[0].Notes);

            Assert.True(vault.DeleteTactic(id));
            Assert.Empty(vault.List());
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ShortlistVaultExportsCsv()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"shinryo-origin-sl-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var sl = new ShortlistVault(Path.Combine(dir, "shortlists.json"));
            sl.AddPlayer("primary", 50001);
            var b = sl.LoadBuckets().First(x => x.Id == "primary");
            Assert.Contains(50001, b.PlayerIds);

            var world = SandboxWorldGenerator.Create();
            string csv = ShortlistVault.ExportPlayersCsv(world.Players.Take(5), world.GameDate);
            Assert.Contains("ID,Name,Age,Nation,Club,Pos,CA,PA,ValueEUR,WageEUR", csv);

            string customId = sl.CreateBucket("Wonderkids U21");
            sl.AddPlayer(customId, world.Players[0].Id);
            Assert.Contains(sl.LoadBuckets(), x => x.Id == customId && x.PlayerIds.Contains(world.Players[0].Id));

            string json = ShortlistVault.ExportPlayersJson(world.Players.Take(3), world.GameDate);
            Assert.Contains(world.Players[0].DisplayName, json);
            Assert.Contains("\"ca\":", json);

            Assert.True(sl.DeleteBucket(customId));
            Assert.DoesNotContain(sl.LoadBuckets(), x => x.Id == customId);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void UserPreferencesPersistsGraphicsDirectory()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"shinryo-origin-prefs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string prefsPath = Path.Combine(dir, "preferences.json");
            var prefs = new UserPreferences
            {
                Language = UiLanguage.English,
                Theme = UiThemeMode.Light,
                GraphicsDirectory = @"D:\FM27\graphics",
            };
            prefs.Save(prefsPath);

            var reloaded = UserPreferences.Load(prefsPath);
            Assert.Equal(UiLanguage.English, reloaded.Language);
            Assert.Equal(UiThemeMode.Light, reloaded.Theme);
            Assert.Equal(@"D:\FM27\graphics", reloaded.GraphicsDirectory);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
