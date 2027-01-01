using System.Text.Json;
using NewKOF.BattleCore.Data;
using NewKOF.BattleCore.Match;
using NewKOF.BattleCore.Presentation;
using static NewKOF.Game.PackFiles;

namespace NewKOF.Game;

internal sealed record PackCharacter(RosterEntry Entry, AnimationSet Presentation,
    MugenSpriteVisual.PackVisual? Visual, bool UsesBuiltin)
{
    internal static PackCharacter Load(PackFiles files, PackAssets assets, JsonElement row, RosterDatabase roster)
    {
        Fields(row, "fighterId", "fighterPath", "displayName", "displayNameZh", "subtitle", "subtitleZh",
            "mode", "visualId", "presentation", "spriteDirectory", "portrait", "fullBody", "useVisualsFrom");
        string id = Identifier(row, "fighterId");
        string file = Text(row, "fighterPath", 180);
        string path = files.Key(file);
        var json = files.Json(file);
        var moves = json.GetProperty("moves");
        if (moves.GetArrayLength() is < 1 or > 512 || json.GetProperty("commands").GetArrayLength() > 512 ||
            json.TryGetProperty("winnerClockSource", out _) || json.TryGetProperty("sourceNeutral", out _) ||
            moves.EnumerateArray().Any(m => m.TryGetProperty("sourceProgram", out _)))
            throw new InvalidDataException("Invalid move/command count or unsupported research program");
        var data = FighterDataLoader.LoadDocument(json.GetRawText(), path);
        if (data.FighterId != id) throw new InvalidDataException($"Fighter ID mismatch: {id}");
        string display = Text(row, "displayName", 32);
        string subtitle = Text(row, "subtitle", 48, "");
        string portrait, fullBody;
        AnimationSet set;
        MugenSpriteVisual.PackVisual? visual = null;
        bool useBuiltin = row.TryGetProperty("useVisualsFrom", out _);
        if (useBuiltin)
        {
            Fields(row, "fighterId", "fighterPath", "displayName", "displayNameZh", "subtitle", "subtitleZh",
                "mode", "useVisualsFrom");
            var original = roster.Get(Identifier(row, "useVisualsFrom"));
            if (original.Hidden || !BattleScene.LoadPresentationSets().TryGetValue(original.FighterId, out var source) ||
                source.VisualId != original.VisualId)
                throw new InvalidDataException("Expected an official playable fighter with a matching presentation");
            // A variant deliberately keeps the base visual ID. Only combat values/commands are independent.
            var baseMoves = original.CatalogEntry.Definition.Moves.ToDictionary(m => m.MoveId, StringComparer.Ordinal);
            foreach (var move in data.Definition.Moves)
                if (!baseMoves.TryGetValue(move.MoveId, out var previous) || move.Projectiles.Any(projectile =>
                    !previous.Projectiles.Any(p => p.ProjectileTypeId == projectile.ProjectileTypeId)))
                    throw new InvalidDataException("New moves or projectile visuals require a custom presentation");
            set = new AnimationSet(id, source.Clips, source.States, source.Moves, source.VisualId);
            portrait = original.PortraitPath;
            fullBody = original.FullBodyPath;
        }
        else
        {
            string presentation = Text(row, "presentation", 180);
            set = PresentationDataLoader.Load(files.Json(presentation).GetRawText(), files.Key(presentation));
            if (set.FighterId != id || set.VisualId != Identifier(row, "visualId") ||
                set.Moves.Keys.Any(key => !data.Definition.Moves.Any(m => m.MoveId == key)))
                throw new InvalidDataException("Presentation identity or move mismatch");
            portrait = assets.Texture(Text(row, "portrait", 180));
            fullBody = assets.Texture(Text(row, "fullBody", 180));
            if (row.TryGetProperty("spriteDirectory", out _))
                visual = new MugenSpriteVisual.PackVisual(files, assets, Text(row, "spriteDirectory", 160),
                    set.VisualId, data.Definition);
        }
        if (!SpriteBinding.ValidId(set.VisualId))
            throw new InvalidDataException("Invalid visual ID");
        var entry = new RosterEntry
        {
            FighterId = id, DisplayName = display, DisplayNameZh = Text(row, "displayNameZh", 32, display),
            Subtitle = subtitle, SubtitleZh = Text(row, "subtitleZh", 48, subtitle), Mode = Text(row, "mode", 24, "MOD"),
            VisualId = set.VisualId, PortraitPath = portrait, FullBodyPath = fullBody, Hidden = false,
            FighterPath = path, CatalogEntry = new FighterCatalogEntry(id, display, path, data.Definition),
        };
        return new PackCharacter(entry, set, visual, useBuiltin);
    }
}
