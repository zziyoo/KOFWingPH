using Godot;

namespace NewKOF.Game;

public sealed partial class GameRoot
{
    private const int PacksPerPage = 5;
    private int _packPage;
    private static int PackPages => Math.Max(1,
        (ExternalResources.Packs.Count + ExternalResources.Rejections.Count + PacksPerPage - 1) / PacksPerPage);
    private static Color ResourceColor => ExternalResources.Rejections.Count > 0 ? GameUi.Gold : GameUi.Cyan;
    private static string ResourceSummary => ResourcePolicy.Tournament ? L10n.T("packs.locked")
        : ResourcePolicy.DisablePacks ? L10n.T("packs.disabled")
        : string.Format(L10n.T("packs.status"), ExternalResources.Packs.Count, ExternalResources.Rejections.Count);

    private void BuildResourcePacks()
    {
        _backdrop.Dimmed = true;
        _backdrop.Art = LoadTex("res://data/ui/wing/menu-gears.png");
        AddLabel(_ui, L10n.T("packs.title"), new Vector2(78, 36), new Vector2(560, 72), 42, _extra, Colors.White);
        AddLabel(_ui, ResourceSummary, new Vector2(642, 52), new Vector2(550, 42), 21, _bold, ResourceColor,
            HorizontalAlignment.Right);
        var info = AddPanel(new Rect2(76, 122, 1128, 474), GameUi.Panel, new Color(1, 1, 1, .16f));
        if (ResourcePolicy.DisablePacks)
        {
            AddCentered(ResourceSummary, 272, 34, _extra, GameUi.Cyan);
            if (ResourcePolicy.Tournament)
                AddCentered(L10n.T("packs.verify"), 344, 21, _regular, GameUi.Text);
        }
        else
        {
            AddLabel(info, ExternalResources.UserDirectory, new Vector2(26, 12), new Vector2(1076, 30), 18, _bold, GameUi.Cyan);
            AddLabel(info, L10n.T("packs.install"), new Vector2(26, 44), new Vector2(1076, 26), 16, _regular, GameUi.Text);
            AddLabel(info, L10n.T("packs.portable"), new Vector2(26, 70), new Vector2(1076, 26), 16, _regular, GameUi.Muted);
            for (int i = 0; i < PacksPerPage; i++)
            {
                int index = _packPage * PacksPerPage + i;
                int y = 110 + i * 70;
                if (index < ExternalResources.Packs.Count)
                {
                    var pack = ExternalResources.Packs[index];
                    AddLabel(info, $"{pack.Id}    v{pack.Version}", new Vector2(26, y), new Vector2(565, 30), 20, _bold);
                    string counts = string.Format(L10n.T("packs.counts"), pack.Characters.Count, pack.Stages.Count, pack.Music.Count);
                    AddLabel(info, counts, new Vector2(595, y), new Vector2(507, 30), 16, _regular, GameUi.Gold,
                        HorizontalAlignment.Right);
                    AddLabel(info, $"SHA-256   {pack.Digest}", new Vector2(26, y + 30), new Vector2(1076, 25), 15, _regular, GameUi.Muted);
                }
                else if (index - ExternalResources.Packs.Count < ExternalResources.Rejections.Count)
                {
                    string reason = ExternalResources.Rejections[index - ExternalResources.Packs.Count];
                    AddLabel(info, L10n.T("packs.rejected") + "   ·   " + reason, new Vector2(26, y), new Vector2(1076, 62),
                        16, _regular, GameUi.Gold).AutowrapMode = TextServer.AutowrapMode.WordSmart;
                }
                else
                {
                    if (index == 0) AddCentered(L10n.T("packs.empty"), 332, 26, _bold, GameUi.Muted);
                    break;
                }
            }
            if (ExternalResources.Packs.Count > 0)
                AddLabel(_ui, L10n.T("packs.digest") + "    " + ExternalResources.Fingerprint, new Vector2(82, 606),
                    new Vector2(1110, 28), 16, _regular, GameUi.Text);
        }
        AddLabel(_ui, L10n.T("packs.help"), new Vector2(82, 650), new Vector2(750, 30), 17, _regular, GameUi.Muted);
        AddLabel(_ui, $"‹   {_packPage + 1} / {PackPages}   ›", new Vector2(988, 646), new Vector2(206, 38), 21, _bold,
            GameUi.Gold, HorizontalAlignment.Right);
    }
}
