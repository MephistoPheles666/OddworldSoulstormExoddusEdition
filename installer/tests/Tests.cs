using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ExoddusSetup;

internal static class Tests
{
    private static int _failures;
    private static string _root;
    private static int _folder;

    private static void Check(bool condition, string what)
    {
        if (condition) return;
        _failures++;
        Console.WriteLine("FAIL: " + what);
    }

    private static string NewFolder(string name)
    {
        var path = Path.Combine(_root, (++_folder) + " " + name);
        Directory.CreateDirectory(path);
        return path;
    }

    private static void Put(string root, string relative, string text)
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }

    private static string Text(string root, string relative)
    {
        var path = Path.Combine(root, relative);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    private static string Game(string name)
    {
        var game = NewFolder(name);
        Put(game, "soulstorm.exe", "game");
        Put(game, "GameAssembly.dll", "game");
        Put(game, "soulstorm_Data/level0", "game");
        return game;
    }

    private static Dictionary<string, byte[]> Payload(string version)
    {
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in new[] { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt",
            "dotnet/coreclr.dll", "BepInEx/core/BepInEx.Core.dll", "BepInEx/config/BepInEx.cfg",
            "BepInEx/plugins/ExoddusMod/ExoddusMod.dll", "BepInEx/plugins/ExoddusMod/licenses/a.txt" })
            files[name] = Encoding.UTF8.GetBytes(version + " " + name);
        return files;
    }

    private static string Snapshot(string root)
    {
        return string.Join("|", Directory.GetFileSystemEntries(root, "*", SearchOption.AllDirectories)
            .Select(p => p.Substring(root.Length) + (File.Exists(p) ? "=" + File.ReadAllText(p) : "/"))
            .OrderBy(s => s, StringComparer.Ordinal).ToArray());
    }

    private static void Locate_FindsTheGameInASecondSteamLibrary()
    {
        var steam = NewFolder("Steam");
        var library = NewFolder("Játékok (D)");
        Put(steam, "steamapps/libraryfolders.vdf", "\"libraryfolders\"\n{\n \"0\"\n {\n  \"path\"\t\t\"" + steam.Replace("\\", "\\\\")
            + "\"\n }\n \"1\"\n {\n  \"path\"\t\t\"" + library.Replace("\\", "\\\\") + "\"\n }\n}\n");
        Put(library, "steamapps/appmanifest_619390.acf", "\"AppState\"\n{\n \"appid\"\t\t\"619390\"\n \"installdir\"\t\t\"Oddworld Soulstorm\"\n}\n");
        var game = Path.Combine(library, "steamapps", "common", "Oddworld Soulstorm");
        Check(GameLocator.Find(new[] { steam }) == null, "an empty game folder is not accepted");
        Put(game, "soulstorm.exe", "x");
        Put(game, "GameAssembly.dll", "x");
        Directory.CreateDirectory(Path.Combine(game, "soulstorm_Data"));
        Check(GameLocator.Find(new[] { steam }) == game, "the game is found through libraryfolders.vdf");
        Check(GameLocator.Find(new[] { Path.Combine(_root, "nowhere") }) == null, "no Steam, no game");
        Check(!GameLocator.IsGameFolder(null) && !GameLocator.IsGameFolder("") && !GameLocator.IsGameFolder(steam), "not game folders");
    }

    private static void Install_FreshThenUninstallLeavesTheGameAsItWas()
    {
        var game = Game("fresh game");
        var before = Snapshot(game);
        var setup = new Installer(game, Payload("v1"));
        Check(setup.State() == LoaderState.None, "fresh: no loader");
        setup.Install(false);
        Check(Text(game, "winhttp.dll") == "v1 winhttp.dll", "loader written");
        Check(Text(game, "BepInEx/plugins/ExoddusMod/ExoddusMod.dll") != null, "mod written");
        Check(setup.State() == LoaderState.Ours, "state after install");
        // what the first start of the game generates
        Put(game, "BepInEx/interop/Assembly-CSharp.dll", "gen");
        Put(game, "BepInEx/unity-libs/a.dll", "gen");
        Put(game, "BepInEx/cache/x", "gen");
        Put(game, "BepInEx/LogOutput.log", "gen");
        Put(game, "BepInEx/config/local.exoddusmod.cfg", "mine");
        Put(game, "BepInEx/plugins/ExoddusMod/carried-items.txt", "mine");
        Check(setup.Uninstall() == UninstallResult.Everything, "everything removed");
        Check(Snapshot(game) == before, "the game folder is as before: " + Snapshot(game));
        Check(setup.Uninstall() == UninstallResult.NotInstalled, "nothing left to remove");
    }

    private static void Install_UpdateReplacesTheModAndKeepsSettings()
    {
        var game = Game("update");
        new Installer(game, Payload("v1")).Install(false);
        Put(game, "BepInEx/config/BepInEx.cfg", "edited");
        Put(game, "BepInEx/plugins/ExoddusMod/carried-items.txt", "mine");
        var second = new Installer(game, Payload("v2"));
        Check(second.State() == LoaderState.Ours, "update sees its own loader");
        second.Install(false);
        Check(Text(game, "BepInEx/plugins/ExoddusMod/ExoddusMod.dll") == "v2 BepInEx/plugins/ExoddusMod/ExoddusMod.dll", "mod updated");
        Check(Text(game, "winhttp.dll") == "v2 winhttp.dll", "own loader updated");
        Check(Text(game, "BepInEx/config/BepInEx.cfg") == "edited", "config kept");
        Check(Text(game, "BepInEx/plugins/ExoddusMod/carried-items.txt") == "mine", "items kept");
        Check(second.Uninstall() == UninstallResult.Everything, "still ours after an update");
        Check(!Directory.Exists(Path.Combine(game, "BepInEx")), "nothing of the loader left");
    }

    private static void Install_SameLoaderPutThereByHand_IsNotOurs()
    {
        var game = Game("by hand");
        var payload = Payload("v1");
        foreach (var file in payload) Put(game, file.Key, Encoding.UTF8.GetString(file.Value));
        var setup = new Installer(game, payload);
        Check(setup.State() == LoaderState.Same, "same files, no manifest");
        setup.Install(false);
        Check(setup.Uninstall() == UninstallResult.ModOnly, "only the mod goes");
        Check(Text(game, "winhttp.dll") != null && Text(game, "BepInEx/core/BepInEx.Core.dll") != null, "loader stays");
        Check(!Directory.Exists(Path.Combine(game, "BepInEx", "plugins", "ExoddusMod")), "mod folder gone");
    }

    private static void Install_Foreign_IsNeverOverwritten()
    {
        var game = Game("foreign");
        Put(game, "winhttp.dll", "someone else's");
        var before = Snapshot(game);
        var setup = new Installer(game, Payload("v1"));
        Check(setup.State() == LoaderState.Foreign, "foreign loader seen");
        var refused = false;
        try { setup.Install(false); }
        catch (InvalidOperationException) { refused = true; }
        Check(refused && Snapshot(game) == before, "refused, nothing touched");
        setup.Install(true);
        Check(Text(game, "winhttp.dll") == "someone else's" && Text(game, "dotnet/coreclr.dll") == null, "loader untouched");
        Check(Text(game, "BepInEx/plugins/ExoddusMod/ExoddusMod.dll") != null, "mod added");
        Check(setup.Uninstall() == UninstallResult.ModOnly, "only the mod goes");
        Check(Text(game, "winhttp.dll") == "someone else's", "foreign loader stays");
    }

    private static void Uninstall_OtherPlugin_KeepsTheLoader()
    {
        var game = Game("other plugin");
        var setup = new Installer(game, Payload("v1"));
        setup.Install(false);
        Put(game, "BepInEx/plugins/Other/Other.dll", "other");
        Check(setup.Uninstall() == UninstallResult.ModOnly, "loader kept for the other plugin");
        Check(Text(game, "winhttp.dll") != null && Text(game, "BepInEx/plugins/Other/Other.dll") == "other", "other plugin intact");
    }

    private static void Install_Rollback_PutsEverythingBack()
    {
        var game = Game("rollback");
        new Installer(game, Payload("v1")).Install(false);
        var before = Snapshot(game);
        var broken = Payload("v2");
        broken["BepInEx/plugins/ExoddusMod/zzz/new.dll"] = null;   // writing this one fails
        var threw = false;
        try { new Installer(game, broken).Install(false); }
        catch (Exception) { threw = true; }
        Check(threw && Snapshot(game) == before, "a failed update leaves the old install: " + Snapshot(game));

        var fresh = Game("rollback fresh");
        var empty = Snapshot(fresh);
        try { new Installer(fresh, broken).Install(false); }
        catch (Exception) { }
        Check(Snapshot(fresh) == empty, "a failed first install leaves nothing: " + Snapshot(fresh));
    }

    private static void Uninstall_BadManifest_DeletesNothingOutsideItsOwn()
    {
        var game = Game("bad manifest");
        var outside = Path.Combine(_root, "keep-me.txt");
        File.WriteAllText(outside, "keep");
        var setup = new Installer(game, Payload("v1"));
        setup.Install(false);
        File.AppendAllText(Path.Combine(game, "BepInEx/plugins/ExoddusMod/install-manifest.txt"),
            "file=../keep-me.txt\r\nfile=soulstorm.exe\r\nfile=BepInEx/../GameAssembly.dll\r\nfile=" + outside
            + "\r\nfile=soulstorm_Data/level0\r\n");
        setup.Uninstall();
        Check(File.Exists(outside) && Text(game, "soulstorm.exe") == "game" && Text(game, "GameAssembly.dll") == "game"
            && Text(game, "soulstorm_Data/level0") == "game", "nothing but its own files");
    }

    private static void Install_RefusesWhatIsNotTheGame()
    {
        var folder = NewFolder("not a game");
        var refused = false;
        try { new Installer(folder, Payload("v1")).Install(false); }
        catch (InvalidOperationException) { refused = true; }
        Check(refused && Directory.GetFileSystemEntries(folder).Length == 0, "not a game folder");
    }

    private static void Backup_CopiesEveryFileAndNeverOverwrites()
    {
        var saves = NewFolder("saves");
        var backups = NewFolder("backups");
        var now = new DateTime(2026, 12, 8, 21, 0, 0);
        Check(SaveBackup.Run(Path.Combine(_root, "no saves"), backups, now) == null, "no save folder");
        Check(SaveBackup.Run(saves, backups, now) == null, "empty save folder");
        Put(saves, "Profile0.odd", "p");
        Put(saves, "sub/Checkpoint0.odd", "c");
        var first = SaveBackup.Run(saves, backups, now);
        var second = SaveBackup.Run(saves, backups, now);
        Check(Text(first, "Profile0.odd") == "p" && Text(first, "sub/Checkpoint0.odd") == "c", "copied");
        Check(first != second && Text(second, "Profile0.odd") == "p", "a second backup gets its own folder");
    }

    private static int Main(string[] args)
    {
        _root = Path.Combine(Path.GetTempPath(), "exoddus-setup-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        try
        {
            Locate_FindsTheGameInASecondSteamLibrary();
            Install_FreshThenUninstallLeavesTheGameAsItWas();
            Install_UpdateReplacesTheModAndKeepsSettings();
            Install_SameLoaderPutThereByHand_IsNotOurs();
            Install_Foreign_IsNeverOverwritten();
            Uninstall_OtherPlugin_KeepsTheLoader();
            Install_Rollback_PutsEverythingBack();
            Uninstall_BadManifest_DeletesNothingOutsideItsOwn();
            Install_RefusesWhatIsNotTheGame();
            Backup_CopiesEveryFileAndNeverOverwrites();
        }
        finally { Directory.Delete(_root, true); }
        Console.WriteLine(_failures == 0 ? "OK" : _failures + " check(s) failed");
        return _failures == 0 ? 0 : 1;
    }
}
