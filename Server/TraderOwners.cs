using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using Path = System.IO.Path;

namespace ImprovedTabUI.Server;

[Injectable(InjectionType.Singleton)]
public class TraderOwners(TradersTable tradersTable, IReadOnlyList<SptMod> loadedMods)
{
    private const long MaxFileSize = 64L * 1024 * 1024;

    private static readonly HashSet<string> VanillaTraders = new HashSet<string>
    {
        "54cb50c76803fa8b248b4571",
        "54cb57776803fa99248b456e",
        "579dc571d53a0658a154fbec",
        "58330581ace78e27b8b10cee",
        "5935c25fb3acc3127c3d8cd9",
        "5a7c2eca46aef81a7ca2145d",
        "5ac3b934156ae10c4430e83c",
        "5c0647fdd443bc2504c2d371",
        "638f541a29ffd1183d187f57",
        "656f0f98d80a697f855d34b1",
        "6617beeaa9cfa777ca915b7c",
        "6864e812f9fe664cb8b8e152"
    };

    private static readonly string[] Extensions = { ".dll", ".json", ".jsonc", ".json5" };
    private static readonly byte[] Nickname = Encoding.ASCII.GetBytes("\"nickname\"");

    private readonly object _lock = new object();
    private Dictionary<string, string> _owners;

    public Dictionary<string, string> Owners()
    {
        lock (_lock)
        {
            return _owners ??= Find();
        }
    }

    private Dictionary<string, string> Find()
    {
        Dictionary<string, string> owners = new Dictionary<string, string>();

        foreach (KeyValuePair<MongoId, Trader> pair in tradersTable)
        {
            string id = pair.Key.ToString();

            if (VanillaTraders.Contains(id))
            {
                continue;
            }

            string owner = OwnerOf(id, pair.Value?.Base?.Nickname);

            if (owner != null)
            {
                owners[id] = owner;
            }
        }

        return owners;
    }

    private string OwnerOf(string id, string nickname)
    {
        byte[] ascii = Encoding.ASCII.GetBytes(id);
        byte[] wide = Encoding.Unicode.GetBytes(id);
        List<SptMod> matches = new List<SptMod>();
        SptMod defines = null;

        foreach (SptMod mod in loadedMods)
        {
            if (mod?.ModMetadata == null || mod.ModMetadata is ModMetadata || string.IsNullOrEmpty(mod.Directory) || !Directory.Exists(mod.Directory))
            {
                continue;
            }

            int found = Find(mod.Directory, ascii, wide);

            if (found > 0)
            {
                matches.Add(mod);
            }

            if (found > 1 && defines == null)
            {
                defines = mod;
            }
        }

        if (matches.Count == 0)
        {
            return null;
        }

        string name = Normalize(nickname);
        SptMod named = name.Length > 0
            ? matches.FirstOrDefault(mod => Normalize(mod.ModMetadata.Name).Contains(name) || Normalize(Path.GetFileName(mod.Directory)).Contains(name))
            : null;

        return (named ?? defines ?? matches[0]).ModMetadata.Name;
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

                if (bytes.AsSpan().IndexOf(ascii) < 0 && bytes.AsSpan().IndexOf(wide) < 0)
                {
                    continue;
                }

                found = 1;

                if (!file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && bytes.AsSpan().IndexOf(Nickname) >= 0)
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

    private static string Normalize(string text)
    {
        return string.IsNullOrEmpty(text) ? string.Empty : new string(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    }
}
