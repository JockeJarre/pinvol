using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace PinVol.Core
{
    // All of PinVol's settings in one ZIP, to back them up or move them to another cabinet
    public static class SettingsArchive
    {
        public static readonly string[] Files = { "PinVolSettings.ini", "PinVolTables.ini", "PinVolVol.ini", "PinVolExtras.ini" };
        const long MaxSize = 20 * 1024 * 1024;

        // the files of `folder` that exist, into `zip`; returns their names
        public static List<string> Export(string folder, string zip)
        {
            var done = new List<string>();
            string temp = zip + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
                foreach (string name in Files)
                {
                    string path = Path.Combine(folder, name);
                    if (!File.Exists(path))
                        continue;
                    using (var to = archive.CreateEntry(name).Open())
                    {
                        byte[] bytes = File.ReadAllBytes(path);
                        to.Write(bytes, 0, bytes.Length);
                    }
                    done.Add(name);
                }
            if (File.Exists(zip))
                File.Delete(zip);
            File.Move(temp, zip);
            return done;
        }

        // the settings files in a ZIP (top level, by name; anything else is left alone). Throws when there are none.
        public static Dictionary<string, byte[]> Read(string zip)
        {
            var found = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            using (var stream = new FileStream(zip, FileMode.Open, FileAccess.Read))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string name = Files.FirstOrDefault(f => string.Equals(f, entry.FullName, StringComparison.OrdinalIgnoreCase));
                    if (name == null)
                        continue;
                    if (entry.Length > MaxSize)
                        throw new InvalidDataException(name + " is far too big to be a settings file");
                    using (var from = entry.Open())
                    using (var copy = new MemoryStream())
                    {
                        from.CopyTo(copy);
                        found[name] = copy.ToArray();
                    }
                }
            if (found.Count == 0)
                throw new InvalidDataException("There are no PinVol settings files in this ZIP");
            return found;
        }

        // write them into `folder`; the files there now are copied to `backup` first
        public static void Apply(string folder, Dictionary<string, byte[]> files, string backup)
        {
            Directory.CreateDirectory(backup);
            foreach (string name in Files)
            {
                string path = Path.Combine(folder, name);
                if (File.Exists(path))
                    File.Copy(path, Path.Combine(backup, name), true);
            }
            foreach (var file in files)
                File.WriteAllBytes(Path.Combine(folder, file.Key), file.Value);
        }
    }
}
