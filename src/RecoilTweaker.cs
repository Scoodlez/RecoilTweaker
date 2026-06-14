using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Services;
using Range = SemanticVersioning.Range;

namespace RecoilTweaker;

// ──────────────────────────────────────────────
// Mod Metadata
// ──────────────────────────────────────────────
public record ModMetadata : AbstractModMetadata
{
    public override string ModGuid { get; init; } = "com.user.recoiltweaker";
    public override string Name { get; init; } = "RecoilTweaker";
    public override string Author { get; init; } = "user";
    public override List<string>? Contributors { get; init; } = null;
    public override SemanticVersioning.Version Version { get; init; } = new("1.0.0");
    public override Range SptVersion { get; init; } = new("~4.0.0");
    public override string License { get; init; } = "MIT";
    public override List<string>? Incompatibilities { get; init; } = null;
    public override Dictionary<string, Range>? ModDependencies { get; init; } = null;
    public override string? Url { get; init; } = null;
    public override bool? IsBundleMod { get; init; } = false;
}

// ──────────────────────────────────────────────
// Config Model
// ──────────────────────────────────────────────

/// <summary>One entry in weapon_config.json — edit recoil values to taste.</summary>
public class WeaponEntry
{
    public string Name { get; set; } = string.Empty;
    public float RecoilForceBack { get; set; }
    public float RecoilForceUp { get; set; }
    public float RecoilPosZMult { get; set; }
    public float RecolDispersion { get; set; }
}

// ──────────────────────────────────────────────
// Main Mod Class
// ──────────────────────────────────────────────

[Injectable(TypePriority = OnLoadOrder.PostDBModLoader + 1)]
public class RecoilTweakerMod(DatabaseService databaseService) : IOnLoad
{
    private const string Tag = "[RecoilTweaker]";
    private const string ConfigFileName = "weapon_config.json";

    public async Task OnLoad()
    {
        var modDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)
                     ?? AppContext.BaseDirectory;
        var configPath = Path.GetFullPath(Path.Combine(modDir, "db", ConfigFileName));

        if (!File.Exists(configPath))
        {
            Console.WriteLine($"{Tag} WARNING: Config not found at: {configPath}. No changes applied.");
            return;
        }

        Dictionary<string, WeaponEntry>? config;
        try
        {
            var json = await File.ReadAllTextAsync(configPath);
            config = JsonSerializer.Deserialize<Dictionary<string, WeaponEntry>>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine($"{Tag} ERROR: Failed to read config: {ex.Message}");
            return;
        }

        if (config is null || config.Count == 0)
        {
            Console.WriteLine($"{Tag} WARNING: Config was empty or could not be parsed.");
            return;
        }

        var items = databaseService.GetTables().Templates?.Items;
        if (items is null)
        {
            Console.WriteLine($"{Tag} ERROR: Item database is null — aborting.");
            return;
        }

        int patched = 0;
        int skipped = 0;

        foreach (var (templateId, entry) in config)
        {
            if (!items.TryGetValue(templateId, out var item))
            {
                skipped++;
                continue;
            }

            var props = item.Properties;
            if (props is null)
            {
                skipped++;
                continue;
            }

            props.RecoilForceBack = entry.RecoilForceBack;
            props.RecoilForceUp = entry.RecoilForceUp;
            props.RecoilPosZMult = entry.RecoilPosZMult;
            props.RecolDispersion = entry.RecolDispersion;
            patched++;
        }

        Console.WriteLine($"{Tag} Done — {patched} weapons patched, {skipped} skipped.");
        await Task.CompletedTask;
    }
}
