using Augram.App.Components.ListEditing;
using Augram.Core.Gestures;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;

namespace Augram.App.Components.CommandTree;

/// <summary>
/// Lookless command row of the <see cref="CommandTree"/> (F5a): the gesture's glyph, or a trigger
/// badge ("Wheel up", "No trigger") when there is no glyph to draw, the name (editable in place), the
/// category tag when the item has one (an app group with categories), the step summary, the F8
/// platform badge when the command has one (its marker sentence the tooltip; <c>:platform-warn</c> when it wants a look), and the
/// active toggle. Marked <c>:elsewhere</c> for a command used only on the
/// other platform (F8), listed while the list shows other platforms, and <c>:nested</c> for a command under a hold remap
/// (indented one level more, under its hold remap's header).
/// </summary>
[PseudoClasses(":elsewhere", ":nested", ":platform-warn")]
public sealed class CommandRow : ItemRow
{
    public static readonly StyledProperty<CommandItem?> ItemProperty =
        AvaloniaProperty.Register<CommandRow, CommandItem?>(nameof(Item));

    public static readonly StyledProperty<string> TriggerTextProperty =
        AvaloniaProperty.Register<CommandRow, string>(nameof(TriggerText), string.Empty);

    public static readonly StyledProperty<string> BadgeTextProperty =
        AvaloniaProperty.Register<CommandRow, string>(nameof(BadgeText), string.Empty);

    public static readonly StyledProperty<string> SummaryTextProperty =
        AvaloniaProperty.Register<CommandRow, string>(nameof(SummaryText), string.Empty);

    public static readonly StyledProperty<string?> MarkerTextProperty =
        AvaloniaProperty.Register<CommandRow, string?>(nameof(MarkerText));

    public static readonly StyledProperty<string?> PlatformTextProperty =
        AvaloniaProperty.Register<CommandRow, string?>(nameof(PlatformText));

    public static readonly StyledProperty<string?> CategoryTextProperty =
        AvaloniaProperty.Register<CommandRow, string?>(nameof(CategoryText));

    public static readonly StyledProperty<IReadOnlyList<GesturePoint>?> PointsProperty =
        AvaloniaProperty.Register<CommandRow, IReadOnlyList<GesturePoint>?>(nameof(Points));

    public static readonly StyledProperty<bool> HasGlyphProperty =
        AvaloniaProperty.Register<CommandRow, bool>(nameof(HasGlyph));

    public static readonly StyledProperty<bool> HasPlatformBadgeProperty =
        AvaloniaProperty.Register<CommandRow, bool>(nameof(HasPlatformBadge));

    public static readonly StyledProperty<bool> HasCategoryProperty =
        AvaloniaProperty.Register<CommandRow, bool>(nameof(HasCategory));

    public static readonly StyledProperty<bool> RequiresWiredProperty =
        AvaloniaProperty.Register<CommandRow, bool>(nameof(RequiresWired));

    public const string WiredTag = "(wired only)";
    public const string WiredTip = "Swipes and the Mute button require a wired controller, or Full wireless mode in Options › General.";

    public CommandItem? Item
    {
        get => GetValue(ItemProperty);
        set => SetValue(ItemProperty, value);
    }

    public string TriggerText
    {
        get => GetValue(TriggerTextProperty);
        private set => SetValue(TriggerTextProperty, value);
    }

    /// <summary>The badge's text when there is no glyph: <see cref="TriggerText"/> one word per line ("Wheel" / "up"), so it never breaks inside a word.</summary>
    public string BadgeText
    {
        get => GetValue(BadgeTextProperty);
        private set => SetValue(BadgeTextProperty, value);
    }

    public string SummaryText
    {
        get => GetValue(SummaryTextProperty);
        private set => SetValue(SummaryTextProperty, value);
    }

    /// <summary>The F8 sentence ("from Windows · 1 needs a macOS version"): the platform badge's tooltip.</summary>
    public string? MarkerText
    {
        get => GetValue(MarkerTextProperty);
        private set => SetValue(MarkerTextProperty, value);
    }

    /// <summary>The platform badge's text ("Win", "Win + Mac"); null when the item has none.</summary>
    public string? PlatformText
    {
        get => GetValue(PlatformTextProperty);
        private set => SetValue(PlatformTextProperty, value);
    }

    /// <summary>The category tag ("General"); null when the item has none.</summary>
    public string? CategoryText
    {
        get => GetValue(CategoryTextProperty);
        private set => SetValue(CategoryTextProperty, value);
    }

    public IReadOnlyList<GesturePoint>? Points
    {
        get => GetValue(PointsProperty);
        private set => SetValue(PointsProperty, value);
    }

    public bool HasGlyph
    {
        get => GetValue(HasGlyphProperty);
        private set => SetValue(HasGlyphProperty, value);
    }

    public bool HasPlatformBadge
    {
        get => GetValue(HasPlatformBadgeProperty);
        private set => SetValue(HasPlatformBadgeProperty, value);
    }

    public bool HasCategory
    {
        get => GetValue(HasCategoryProperty);
        private set => SetValue(HasCategoryProperty, value);
    }

    /// <summary>Shows <see cref="WiredTag"/> after the name (<see cref="CommandItem.RequiresWired"/>).</summary>
    public bool RequiresWired
    {
        get => GetValue(RequiresWiredProperty);
        private set => SetValue(RequiresWiredProperty, value);
    }

    /// <summary>One word per line, a combination's "+" kept at the end of the word before it: "Right +" / "wheel" / "up".</summary>
    public static string BadgeLines(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = new List<string>();
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (word == "+" && lines.Count > 0)
            {
                lines[^1] += " +";
            }
            else
            {
                lines.Add(word);
            }
        }

        return string.Join('\n', lines);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemProperty)
        {
            var item = Item;
            NameText = item?.Name ?? string.Empty;
            IsActive = item?.IsActive ?? true;
            TriggerText = item?.TriggerText ?? string.Empty;
            BadgeText = BadgeLines(TriggerText);
            SummaryText = item?.StepSummary ?? string.Empty;
            MarkerText = item?.PlatformMarker;
            PlatformText = item?.PlatformBadge?.Text;
            PseudoClasses.Set(":platform-warn", item?.PlatformBadge is { NeedsAttention: true });
            PseudoClasses.Set(":elsewhere", item is { IsElsewhere: true });
            PseudoClasses.Set(":nested", item is { IsUnderHoldRemap: true });
            CategoryText = item?.CategoryLabel;
            Points = item?.GlyphPoints;
            HasGlyph = item?.HasGlyph ?? false;
            HasPlatformBadge = item?.PlatformBadge is not null;
            HasCategory = item?.HasCategoryLabel ?? false;
            RequiresWired = item?.RequiresWired ?? false;
        }
    }
}
