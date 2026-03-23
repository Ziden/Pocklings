using Godot;
using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;
using Pocklings.GodotClient.Presentation.RuleSheetEditor;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Pocklings.GodotClient;

/// <summary>
/// Species Catalog screen: creature card + default gambits + species lore.
/// Mobile-first layout with single-column scroll content.
/// </summary>
public partial class SpeciesCatalogScene : GameScene
{
    private ScreenHeader? _header;
    private OptionButton? _speciesPicker;
    private Button? _prevButton;
    private Button? _nextButton;
    private ScrollContainer? _contentScroll;
    private CreatureCard? _creatureCard;
    private Label? _roleLabel;
    private Label? _statsLabel;
    private VBoxContainer? _gambitsList;
    private Label? _loreBody;

    private IGambitCatalog? _gambitCatalog;
    private IMonsterLoreConfigs? _monsterLoreConfigs;
    private IReadOnlyList<LoreChunk> _generalLore = Array.Empty<LoreChunk>();
    private List<SpeciesDefinition> _species = new();
    private int _selectedIndex;

    public override void RegisterEvents() { }
    public override void UnregisterEvents() { }

    protected override void OnReady()
    {
        _header = GetNodeOrNull<ScreenHeader>("SafeArea/Root/Header");
        _speciesPicker = GetNodeOrNull<OptionButton>("SafeArea/Root/SelectorPanel/SelectorPadding/SelectorRow/SpeciesPicker");
        _prevButton = GetNodeOrNull<Button>("SafeArea/Root/SelectorPanel/SelectorPadding/SelectorRow/PrevButton");
        _nextButton = GetNodeOrNull<Button>("SafeArea/Root/SelectorPanel/SelectorPadding/SelectorRow/NextButton");
        _contentScroll = GetNodeOrNull<ScrollContainer>("SafeArea/Root/ContentScroll");
        _creatureCard = GetNodeOrNull<CreatureCard>("SafeArea/Root/ContentScroll/ContentVBox/CardPanel/CardPadding/CreatureCard");
        _roleLabel = GetNodeOrNull<Label>("SafeArea/Root/ContentScroll/ContentVBox/StatsPanel/StatsVBox/RoleLabel");
        _statsLabel = GetNodeOrNull<Label>("SafeArea/Root/ContentScroll/ContentVBox/StatsPanel/StatsVBox/StatsLabel");
        _gambitsList = GetNodeOrNull<VBoxContainer>("SafeArea/Root/ContentScroll/ContentVBox/GambitsPanel/GambitsVBox/GambitsList");
        _loreBody = GetNodeOrNull<Label>("SafeArea/Root/ContentScroll/ContentVBox/LorePanel/LoreVBox/LoreBody");

        if (_header != null)
        {
            _header.Title = "Species Catalog";
            _header.SetRightText(string.Empty);
            _header.ShowBack(() => SceneNavigator.Go(GetTree(), SceneNavigator.Hub));
        }

        var configs = GameManager.Instance.Configs;
        _gambitCatalog = configs.Get<IGambitCatalog>();
        _generalLore = configs.Get<ILoreChunkConfigs>().All;
        _species = configs.Get<ISpeciesCatalog>().GetAll().OrderBy(s => s.Name).ToList();
        try
        {
            _monsterLoreConfigs = configs.Get<IMonsterLoreConfigs>();
        }
        catch
        {
            _monsterLoreConfigs = null;
        }

        PopulateSpeciesPicker();

        if (_speciesPicker != null)
            _speciesPicker.ItemSelected += index => SelectSpecies((int)index);
        if (_prevButton != null)
            _prevButton.Pressed += () => SelectSpecies(_selectedIndex - 1);
        if (_nextButton != null)
            _nextButton.Pressed += () => SelectSpecies(_selectedIndex + 1);

        SelectSpecies(0);
        UpdateResponsiveLayout();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized)
            UpdateResponsiveLayout();
    }

    private void PopulateSpeciesPicker()
    {
        if (_speciesPicker == null)
            return;

        while (_speciesPicker.ItemCount > 0)
            _speciesPicker.RemoveItem(_speciesPicker.ItemCount - 1);
        foreach (var species in _species)
            _speciesPicker.AddItem(species.Name);
    }

    private void SelectSpecies(int index)
    {
        if (_species.Count == 0)
        {
            if (_roleLabel != null) _roleLabel.Text = "No species configured.";
            if (_statsLabel != null) _statsLabel.Text = string.Empty;
            if (_loreBody != null) _loreBody.Text = "No lore available.";
            ClearGambits();
            return;
        }

        _selectedIndex = Math.Clamp(index, 0, _species.Count - 1);
        var species = _species[_selectedIndex];

        if (_speciesPicker != null && _speciesPicker.ItemCount > 0)
            _speciesPicker.Select(_selectedIndex);

        RenderCard(species);
        RenderSummary(species);
        RenderGambits(species);
        RenderLore(species);

        if (_prevButton != null)
            _prevButton.Disabled = _selectedIndex <= 0;
        if (_nextButton != null)
            _nextButton.Disabled = _selectedIndex >= _species.Count - 1;
    }

    private void RenderCard(SpeciesDefinition species)
    {
        if (_creatureCard == null || _gambitCatalog == null)
            return;

        var preview = CreatureInstance.CreateFromSpecies($"catalog_{species.Id}", species, _gambitCatalog);
        _creatureCard.Bind(preview, species.RoleTag);
    }

    private void RenderSummary(SpeciesDefinition species)
    {
        if (_roleLabel != null)
        {
            var lore = FindMonsterLore(species);
            string type = !string.IsNullOrWhiteSpace(lore?.Type) ? lore!.Type : "Unknown";
            string role = !string.IsNullOrWhiteSpace(lore?.Role) ? lore!.Role : species.RoleTag;
            _roleLabel.Text = $"Type: {type}    Role: {role}";
        }

        if (_statsLabel != null)
        {
            int knownGambits = species.DefaultGambitIds.Count(id =>
                _gambitCatalog != null && _gambitCatalog.Get(id).Id != "none");
            _statsLabel.Text =
                $"Base HP: {species.BaseHp}    Base Energy: {species.BaseEnergy}\n" +
                $"Default Gambits: {knownGambits}";
        }
    }

    private void RenderGambits(SpeciesDefinition species)
    {
        if (_gambitsList == null || _gambitCatalog == null)
            return;

        ClearGambits();

        var gambits = species.DefaultGambitIds
            .Select(id => _gambitCatalog.Get(id))
            .Where(g => g.Id != "none")
            .ToList();

        if (gambits.Count == 0)
        {
            _gambitsList.AddChild(new Label
            {
                Text = "No default gambits for this species.",
                AutowrapMode = TextServer.AutowrapMode.Word
            });
            return;
        }

        int index = 1;
        foreach (var gambit in gambits)
        {
            var panel = new PanelContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };

            var body = new VBoxContainer();
            body.AddThemeConstantOverride("separation", 4);
            panel.AddChild(body);

            var title = new Label
            {
                Text = $"{index}. {gambit.Name}  [{RuleSheetPresenter.FormatEvent(gambit.Event)}]"
            };
            title.Modulate = new Color(0.86f, 0.93f, 0.98f);
            body.AddChild(title);

            body.AddChild(new Label
            {
                Text = $"{RuleSheetPresenter.FormatCondition(gambit)} -> {RuleSheetPresenter.FormatAction(gambit)}",
                AutowrapMode = TextServer.AutowrapMode.Word
            });

            var meta = new Label { Text = RuleSheetPresenter.FormatMeta(gambit) };
            meta.Modulate = new Color(0.71f, 0.76f, 0.85f);
            body.AddChild(meta);

            if (!string.IsNullOrWhiteSpace(gambit.Description))
            {
                var desc = new Label
                {
                    Text = gambit.Description,
                    AutowrapMode = TextServer.AutowrapMode.Word
                };
                desc.Modulate = new Color(0.75f, 0.82f, 0.90f);
                body.AddChild(desc);
            }

            _gambitsList.AddChild(panel);
            index++;
        }
    }

    private void RenderLore(SpeciesDefinition species)
    {
        if (_loreBody == null)
            return;

        var monsterLore = FindMonsterLore(species);
        if (monsterLore != null)
        {
            var sections = new List<string>();
            AddLoreSection(sections, "Status", monsterLore.Status);
            AddLoreSection(sections, "Origin", monsterLore.Origin);
            AddLoreSection(sections, "Purpose", monsterLore.Purpose);
            AddLoreSection(sections, "Nature", monsterLore.Nature);
            AddLoreSection(sections, "Bond Hook", monsterLore.BondHook);
            _loreBody.Text = sections.Count == 0
                ? "No lore entry available for this species yet."
                : string.Join("\n\n", sections);
            return;
        }

        var fallback = _generalLore
            .Where(chunk =>
                ContainsIgnoreCase(chunk.Title, species.Name)
                || ContainsIgnoreCase(chunk.Title, species.Id)
                || ContainsIgnoreCase(chunk.Text, species.Name))
            .Take(3)
            .ToList();

        if (fallback.Count == 0)
        {
            _loreBody.Text = "No lore entry available for this species yet.";
            return;
        }

        _loreBody.Text = string.Join("\n\n", fallback.Select((chunk, i) =>
            $"{i + 1}. {chunk.Title}\n{chunk.Text}"));
    }

    private MonsterLoreEntry? FindMonsterLore(SpeciesDefinition species)
    {
        if (_monsterLoreConfigs == null)
            return null;

        if (_monsterLoreConfigs.TryGetByName(species.Name, out var byName))
            return byName;
        if (_monsterLoreConfigs.TryGetByName(species.Id, out var byId))
            return byId;
        return null;
    }

    private void ClearGambits()
    {
        if (_gambitsList == null)
            return;

        foreach (Node child in _gambitsList.GetChildren().ToArray())
            child.QueueFree();
    }

    private static void AddLoreSection(List<string> sections, string title, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;
        sections.Add($"{title}\n{value.Trim()}");
    }

    private static bool ContainsIgnoreCase(string haystack, string needle)
    {
        if (string.IsNullOrWhiteSpace(haystack) || string.IsNullOrWhiteSpace(needle))
            return false;
        return haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }

    private void UpdateResponsiveLayout()
    {
        Vector2 size = GetViewportRect().Size;
        bool mobile = size.X < 920f;
        bool portrait = size.Y >= size.X;

        if (_prevButton != null)
            _prevButton.CustomMinimumSize = mobile ? new Vector2(72, 52) : new Vector2(56, 44);
        if (_nextButton != null)
            _nextButton.CustomMinimumSize = mobile ? new Vector2(72, 52) : new Vector2(56, 44);
        if (_speciesPicker != null)
            _speciesPicker.CustomMinimumSize = mobile ? new Vector2(0, 52) : new Vector2(0, 44);
        if (_creatureCard != null)
            _creatureCard.CustomMinimumSize = mobile
                ? new Vector2(0, portrait ? 250 : 220)
                : new Vector2(0, 220);
        if (_contentScroll != null)
            _contentScroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
    }
}
