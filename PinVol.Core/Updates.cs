using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PinVol.Core
{
    // The update check, as in the VPX Migration Wizard and DMD Fitter: the newest PinVol-Ltek-<version>.zip
    // on the release-files branch of Ltek/pinvol (GitHub's contents API lists it), checked after download
    // against the file's git hash from that list.
    public static class Updates
    {
        public const string Repo = "Ltek/pinvol";
        public const string Branch = "release-files";
        public const string ListUrl = "https://api.github.com/repos/" + Repo + "/contents/?ref=" + Branch;
        public const string DownloadPrefix = "https://raw.githubusercontent.com/" + Repo + "/" + Branch + "/";
        static readonly Regex NameRe = new Regex(@"^PinVol-Ltek-(\d+(?:\.\d+){1,3})\.zip$", RegexOptions.IgnoreCase);

        [DataContract]
        public sealed class RepoFile
        {
            [DataMember(Name = "name")] public string Name;
            [DataMember(Name = "sha")] public string Sha;
            [DataMember(Name = "size")] public long Size;
            [DataMember(Name = "download_url")] public string DownloadUrl;
        }

        public sealed class Release
        {
            public string Version;
            public string Name;
            public string Url;
            public string GitSha;
            public long Size;
        }

        // "2026.12.25.2" -> (2026, 12, 25, 2); anything else compares as older
        public static int[] VersionKey(string v)
        {
            var nums = Regex.Matches(v ?? "", @"\d+").Cast<Match>().Select(m => int.TryParse(m.Value, out int n) ? n : 0).ToList();
            while (nums.Count < 4) nums.Add(0);
            return nums.Take(4).ToArray();
        }

        public static int Compare(string a, string b)
        {
            int[] x = VersionKey(a), y = VersionKey(b);
            for (int i = 0; i < 4; ++i)
                if (x[i] != y[i]) return x[i].CompareTo(y[i]);
            return 0;
        }

        public static List<RepoFile> ParseListing(string json)
        {
            var ser = new DataContractJsonSerializer(typeof(List<RepoFile>));
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json ?? "")))
                return (List<RepoFile>)ser.ReadObject(ms) ?? new List<RepoFile>();
        }

        // The newest release in the listing, or null when there is none. Only files on our branch count.
        public static Release Newest(IEnumerable<RepoFile> files)
        {
            Release best = null;
            foreach (var f in files)
            {
                if (f == null || f.Name == null || f.DownloadUrl == null)
                    continue;
                Match m = NameRe.Match(f.Name);
                if (!m.Success || !f.DownloadUrl.StartsWith(DownloadPrefix, StringComparison.OrdinalIgnoreCase))
                    continue;
                var r = new Release { Version = m.Groups[1].Value, Name = f.Name, Url = f.DownloadUrl, GitSha = f.Sha, Size = f.Size };
                if (best == null || Compare(r.Version, best.Version) > 0)
                    best = r;
            }
            return best;
        }

        // A release newer than 'current', or null
        public static Release NewerThan(string json, string current)
        {
            Release r = Newest(ParseListing(json));
            return r != null && Compare(r.Version, current) > 0 ? r : null;
        }

        // git's hash of a file's content ("blob <length>\0" + the bytes), as GitHub lists it
        public static string GitBlobSha(byte[] data)
        {
            byte[] head = Encoding.ASCII.GetBytes("blob " + data.Length + "\0");
            using (var sha = SHA1.Create())
            {
                sha.TransformBlock(head, 0, head.Length, null, 0);
                sha.TransformFinalBlock(data, 0, data.Length);
                return string.Concat(sha.Hash.Select(b => b.ToString("x2")));
            }
        }
    }
}
