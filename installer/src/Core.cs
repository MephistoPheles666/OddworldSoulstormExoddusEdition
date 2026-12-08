using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ExoddusSetup
{
    /// <summary>Finds the game through Steam's own records.</summary>
    public static class GameLocator
    {
        public const string AppId = "619390";

        public static bool IsGameFolder(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return File.Exists(Path.Combine(path, "soulstorm.exe")) && File.Exists(Path.Combine(path, "GameAssembly.dll"))
                && Directory.Exists(Path.Combine(path, "soulstorm_Data"));
        }

        public static IList<string> LibraryFolders(string vdf)
        {
            return Values(vdf, "path");
        }

        public static string InstallDir(string acf)
        {
            return Values(acf, "installdir").FirstOrDefault();
        }

        private static IList<string> Values(string text, string key)
        {
            return Regex.Matches(text, "\"" + key + "\"\\s+\"((?:\\\\.|[^\"\\\\])*)\"").Cast<Match>()
                .Select(m => m.Groups[1].Value.Replace("\\\\", "\\")).ToList();
        }

        public static string Find(IEnumerable<string> steamRoots)
        {
            foreach (var root in steamRoots)
            {
                try
                {
                    var libraries = new List<string> { root };
                    var list = Path.Combine(root, "steamapps", "libraryfolders.vdf");
                    if (File.Exists(list)) libraries.AddRange(LibraryFolders(File.ReadAllText(list)));
                    foreach (var library in libraries)
                    {
                        var manifest = Path.Combine(library, "steamapps", "appmanifest_" + AppId + ".acf");
                        if (!File.Exists(manifest)) continue;
                        var folder = InstallDir(File.ReadAllText(manifest));
                        if (folder == null) continue;
                        var game = Path.Combine(library, "steamapps", "common", folder);
                        if (IsGameFolder(game)) return game;
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (ArgumentException) { }
            }
            return null;
        }

        public static IEnumerable<string> SteamRoots()
        {
            var found = new List<string>();
            AddFromRegistry(found, Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath");
            AddFromRegistry(found, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
            AddFromRegistry(found, Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath");
            found.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            return found.Distinct(StringComparer.OrdinalIgnoreCase);
        }

        private static void AddFromRegistry(List<string> found, RegistryKey hive, string key, string value)
        {
            try
            {
                using (var opened = hive.OpenSubKey(key))
                {
                    var path = opened == null ? null : opened.GetValue(value) as string;
                    if (!string.IsNullOrEmpty(path)) found.Add(path.Replace('/', '\\'));
                }
            }
            catch (Exception) { }   // no Steam recorded there
        }
    }

    /// <summary>A verified copy of the save folder.</summary>
    public static class SaveBackup
    {
        public static string DefaultSaveFolder()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow",
                "Oddworld Inhabitants Inc", "Oddworld_ Soulstorm Enhanced Edition");
        }

        /// <returns>The folder of the copy, or null when there is nothing to copy.</returns>
        public static string Run(string saves, string backupRoot, DateTime now)
        {
            if (!Directory.Exists(saves)) return null;
            var files = Directory.GetFiles(saves, "*", SearchOption.AllDirectories);
            if (files.Length == 0) return null;

            var name = "saves-" + now.ToString("yyyyMMdd-HHmmss");
            var target = Path.Combine(backupRoot, name);
            for (var i = 2; Directory.Exists(target); i++) target = Path.Combine(backupRoot, name + "-" + i);
            var start = saves.TrimEnd('\\').Length + 1;
            foreach (var file in files)
            {
                var copy = Path.Combine(target, file.Substring(start));
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(file, copy, false);
                if (Hash(file) != Hash(copy)) throw new IOException("The copy differs from the original: " + file);
            }
            return target;
        }

        private static string Hash(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream));
        }
    }

    public static class Payload
    {
        public static IDictionary<string, byte[]> Read(Stream zip)
        {
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            using (var archive = new ZipArchive(zip, ZipArchiveMode.Read))
            {
                foreach (var entry in archive.Entries)
                {
                    if (entry.FullName.EndsWith("/")) continue;
                    using (var source = entry.Open())
                    using (var memory = new MemoryStream())
                    {
                        source.CopyTo(memory);
                        files[entry.FullName] = memory.ToArray();
                    }
                }
            }
            return files;
        }
    }

    public enum LoaderState { None, Ours, Same, Foreign }

    public enum UninstallResult { NotInstalled, ModOnly, Everything }

    /// <summary>
    /// Puts the loader (BepInEx) and the mod into a game folder and takes them out again. A manifest in the mod's
    /// folder records what the installer created itself; only that, and what the loader generates, is ever removed.
    /// </summary>
    public sealed class Installer
    {
        private const string ModFolder = "BepInEx/plugins/ExoddusMod";
        private const string ManifestFile = ModFolder + "/install-manifest.txt";
        private const string ModConfig = "BepInEx/config/local.exoddusmod.cfg";

        private static readonly string[] RootFiles = { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt" };
        private static readonly string[] GeneratedFolders = { "BepInEx/interop", "BepInEx/unity-libs", "BepInEx/cache" };
        private static readonly string[] GeneratedFiles =
            { "BepInEx/LogOutput.log", "BepInEx/ErrorLog.log", "BepInEx/config/BepInEx.cfg" };

        private readonly string _game;
        private readonly IDictionary<string, byte[]> _payload;

        public Installer(string game, IDictionary<string, byte[]> payload)
        {
            _game = game;
            _payload = payload;
        }

        private string Full(string relative)
        {
            return Path.Combine(_game, relative.Replace('/', '\\'));
        }

        private static bool IsModFile(string relative)
        {
            return relative.StartsWith(ModFolder + "/", StringComparison.OrdinalIgnoreCase);
        }

        // Settings a player may have edited are written only where there are none.
        private static bool IsSetting(string relative)
        {
            return relative.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)
                || relative.EndsWith(".ini", StringComparison.OrdinalIgnoreCase);
        }

        public LoaderState State()
        {
            bool ownsLoader;
            ReadManifest(out ownsLoader);
            if (ownsLoader) return LoaderState.Ours;

            var present = File.Exists(Full("winhttp.dll"))
                || (Directory.Exists(Full("BepInEx/core")) && Directory.GetFiles(Full("BepInEx/core")).Length > 0);
            if (!present) return LoaderState.None;

            foreach (var file in _payload)
            {
                var telling = file.Key.Equals("winhttp.dll", StringComparison.OrdinalIgnoreCase)
                    || file.Key.StartsWith("BepInEx/core/", StringComparison.OrdinalIgnoreCase);
                if (telling && File.Exists(Full(file.Key)) && !File.ReadAllBytes(Full(file.Key)).SequenceEqual(file.Value))
                    return LoaderState.Foreign;
            }
            // A loader without our own core files is some other kind.
            return File.Exists(Full("BepInEx/core/BepInEx.Core.dll")) ? LoaderState.Same : LoaderState.Foreign;
        }

        /// <param name="keepForeign">With another loader present: add the mod only, leaving that loader alone.</param>
        public void Install(bool keepForeign)
        {
            if (!GameLocator.IsGameFolder(_game)) throw new InvalidOperationException("Not the game's folder: " + _game);
            var state = State();
            if (state == LoaderState.Foreign && !keepForeign)
                throw new InvalidOperationException("Another loader is already installed.");

            bool wasOurs;
            var recorded = new HashSet<string>(ReadManifest(out wasOurs), StringComparer.OrdinalIgnoreCase);
            var ownsLoader = state == LoaderState.None || state == LoaderState.Ours;

            var replaced = new List<KeyValuePair<string, byte[]>>();   // what was there before each write
            var made = new List<string>();                             // folders created on the way
            try
            {
                foreach (var file in _payload.OrderBy(f => f.Key, StringComparer.OrdinalIgnoreCase))
                {
                    var relative = file.Key;
                    if (!Allowed(relative)) throw new InvalidOperationException("Unexpected file in the package: " + relative);
                    var path = Full(relative);
                    var exists = File.Exists(path);
                    if (!IsModFile(relative))
                    {
                        if (state == LoaderState.Foreign) continue;
                        // Overwritten only if the installer put it there itself.
                        if (exists && (IsSetting(relative) || !recorded.Contains(relative))) continue;
                    }
                    Write(path, file.Value, replaced, made);
                    if (!exists) recorded.Add(relative);
                }

                var lines = new List<string> { "loader=" + (ownsLoader ? "installer" : "existing") };
                lines.AddRange(recorded.OrderBy(r => r, StringComparer.OrdinalIgnoreCase).Select(r => "file=" + r));
                Write(Full(ManifestFile), Encoding.UTF8.GetBytes(string.Join("\r\n", lines.ToArray()) + "\r\n"), replaced, made);
            }
            catch (Exception)
            {
                Undo(replaced, made);
                throw;
            }
        }

        private static void Write(string path, byte[] content, List<KeyValuePair<string, byte[]>> replaced, List<string> made)
        {
            MakeFolder(Path.GetDirectoryName(path), made);
            replaced.Add(new KeyValuePair<string, byte[]>(path, File.Exists(path) ? File.ReadAllBytes(path) : null));
            File.WriteAllBytes(path, content);
        }

        private static void MakeFolder(string folder, List<string> made)
        {
            if (Directory.Exists(folder)) return;
            MakeFolder(Path.GetDirectoryName(folder), made);
            Directory.CreateDirectory(folder);
            made.Add(folder);
        }

        private static void Undo(List<KeyValuePair<string, byte[]>> replaced, List<string> made)
        {
            for (var i = replaced.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (replaced[i].Value != null) File.WriteAllBytes(replaced[i].Key, replaced[i].Value);
                    else File.Delete(replaced[i].Key);
                }
                catch (Exception) { }   // the first error is the one to report
            }
            for (var i = made.Count - 1; i >= 0; i--) RemoveIfEmpty(made[i]);
        }

        public UninstallResult Uninstall()
        {
            if (!GameLocator.IsGameFolder(_game)) throw new InvalidOperationException("Not the game's folder: " + _game);
            if (!Directory.Exists(Full(ModFolder)) && !File.Exists(Full(ModConfig))) return UninstallResult.NotInstalled;

            bool ownsLoader;
            var recorded = ReadManifest(out ownsLoader);
            var removeLoader = ownsLoader && !HasOtherPlugins();

            if (!removeLoader)
            {
                DeleteFolder(Full(ModFolder));
                Delete(Full(ModConfig));
                return UninstallResult.ModOnly;
            }

            // The manifest lives in the mod's folder, which therefore goes last: an interrupted run can be repeated.
            foreach (var relative in recorded.Where(r => Allowed(r) && !IsModFile(r))) Delete(Full(relative));
            foreach (var folder in GeneratedFolders) DeleteFolder(Full(folder));
            foreach (var file in GeneratedFiles) Delete(Full(file));
            Delete(Full(ModConfig));
            DeleteFolder(Full(ModFolder));
            RemoveEmptyTree(Full("BepInEx"));
            RemoveEmptyTree(Full("dotnet"));
            return UninstallResult.Everything;
        }

        private bool HasOtherPlugins()
        {
            foreach (var folder in new[] { "BepInEx/plugins", "BepInEx/patchers" })
            {
                if (!Directory.Exists(Full(folder))) continue;
                if (Directory.GetFiles(Full(folder), "*.dll", SearchOption.AllDirectories)
                    .Any(f => !f.StartsWith(Full(ModFolder) + "\\", StringComparison.OrdinalIgnoreCase))) return true;
            }
            return false;
        }

        // Only paths the installer could have created: never the game's own files, never outside the folder.
        private static bool Allowed(string relative)
        {
            if (relative.Length == 0 || relative.Contains("..") || relative.Contains(":") || relative.Contains("\\")
                || relative.StartsWith("/")) return false;
            return relative.StartsWith("BepInEx/", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("dotnet/", StringComparison.OrdinalIgnoreCase)
                || RootFiles.Contains(relative, StringComparer.OrdinalIgnoreCase);
        }

        private IList<string> ReadManifest(out bool ownsLoader)
        {
            ownsLoader = false;
            var path = Full(ManifestFile);
            if (!File.Exists(path)) return new List<string>();
            var lines = File.ReadAllLines(path);
            ownsLoader = lines.Contains("loader=installer");
            return lines.Where(l => l.StartsWith("file=")).Select(l => l.Substring(5)).Where(Allowed).ToList();
        }

        private static void Delete(string path)
        {
            if (!File.Exists(path)) return;
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        }

        private static void DeleteFolder(string path)
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }

        private static void RemoveIfEmpty(string folder)
        {
            try
            {
                if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
            }
            catch (IOException) { }
        }

        private static void RemoveEmptyTree(string folder)
        {
            if (!Directory.Exists(folder)) return;
            foreach (var child in Directory.GetDirectories(folder)) RemoveEmptyTree(child);
            RemoveIfEmpty(folder);
        }
    }
}
