using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SPT.Common.Http;

namespace ImprovedTabUI.Eft
{
    internal static class TraderOwners
    {
        private const string Route = "/improvedtabui/traderowners";
        private const long MaxFileSize = 64L * 1024 * 1024;

        private static readonly string[] Extensions = { ".dll", ".json", ".jsonc", ".json5" };
        private static readonly byte[] Nickname = Encoding.ASCII.GetBytes("\"nickname\"");
        private static readonly object Lock = new object();

        private static Dictionary<string, string> _owners = new Dictionary<string, string>();
        private static bool _started;

        internal static void Load(IEnumerable<string> traderIds)
        {
            if (_started)
            {
                return;
            }

            _started = true;
            List<string> ids = traderIds.ToList();
            Task.Run(() =>
            {
                Dictionary<string, string> owners = FromServer() ?? FromFolders(ids);

                lock (Lock)
                {
                    _owners = owners;
                }
            });
        }

        internal static string NameOf(string traderId)
        {
            lock (Lock)
            {
                return traderId != null && _owners.TryGetValue(traderId, out string name) ? name : null;
            }
        }

        private static Dictionary<string, string> FromServer()
        {
            try
            {
                string json = RequestHandler.GetJson(Route);
                return string.IsNullOrEmpty(json) || !json.TrimStart().StartsWith("{") ? null : JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static Dictionary<string, string> FromFolders(List<string> ids)
        {
            Dictionary<string, string> owners = new Dictionary<string, string>();

            if (!RequestHandler.IsLocal)
            {
                return owners;
            }

            string root = BepInEx.Paths.GameRootPath;
            string mods = new[] { Path.Combine(root, "SPT_Runtime", "user", "mods"), Path.Combine(root, "user", "mods") }.FirstOrDefault(Directory.Exists);

            if (mods == null)
            {
                return owners;
            }

            foreach (string id in ids)
            {
                byte[] ascii = Encoding.ASCII.GetBytes(id);
                byte[] wide = Encoding.Unicode.GetBytes(id);

                string first = null;

                foreach (string folder in Directory.GetDirectories(mods))
                {
                    int found = Find(folder, ascii, wide);

                    if (found > 1)
                    {
                        first = folder;
                        break;
                    }

                    if (found > 0 && first == null)
                    {
                        first = folder;
                    }
                }

                if (first != null)
                {
                    owners[id] = Path.GetFileName(first);
                }
            }

            return owners;
        }

        private static int Find(string folder, byte[] ascii, byte[] wide)
        {
            int found = 0;

            foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                if (!Extensions.Contains(Path.GetExtension(file).ToLowerInvariant()))
                {
                    continue;
                }

                try
                {
                    if (new FileInfo(file).Length > MaxFileSize)
                    {
                        continue;
                    }

                    byte[] bytes = File.ReadAllBytes(file);

                    if (!IndexOf(bytes, ascii) && !IndexOf(bytes, wide))
                    {
                        continue;
                    }

                    found = 1;

                    if (!file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && IndexOf(bytes, Nickname))
                    {
                        return 2;
                    }
                }
                catch (Exception)
                {
                }
            }

            return found;
        }

        private static bool IndexOf(byte[] bytes, byte[] pattern)
        {
            for (int i = 0; i <= bytes.Length - pattern.Length; i++)
            {
                int j = 0;

                while (j < pattern.Length && bytes[i + j] == pattern[j])
                {
                    j++;
                }

                if (j == pattern.Length)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
