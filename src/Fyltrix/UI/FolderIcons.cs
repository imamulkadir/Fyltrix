using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Fyltrix' own folder icons, for the file list and the favourites: drawn in the style chosen under Settings > Appearance, with
/// a symbol that follows from the folder's name or was picked by the user. Nothing is written into the folders.</summary>
internal static class FolderIcons
{
    internal static readonly (FolderIconStyle Style, string Name)[] Styles =
    {
        (FolderIconStyle.Flat, "Flat"), (FolderIconStyle.TwoTone, "Two-tone"), (FolderIconStyle.Outline, "Outline"), (FolderIconStyle.Badge, "Badge"), (FolderIconStyle.Tile, "Tile"), (FolderIconStyle.Windows, "Windows icons"),
    };

    /// <summary>What a folder is for. The id is saved in the settings: never change or reuse one.</summary>
    /// <param name="Words">Names that stand for it, in lower case. In a longer name the last one counts: "Holiday pictures".</param>
    internal sealed record Kind(string Id, string Name, string Glyph, string Dark, string Light, string Words);

    internal static readonly Kind Plain = new("plain", "Plain folder", "", "#F2C14E", "#D99A1C", "");
    internal static readonly IReadOnlyList<Kind> Kinds = new Kind[]
    {
        new("work", "Work", "\uE821", "#5AA9FF", "#0B5CC4", "work job jobs office business company clients client customers"),
        new("projects", "Projects", "\uE943", "#4FD6BE", "#0A7D6C", "projects project code source src dev development repos repositories git scripts"),
        new("documents", "Documents", "\uE8A5", "#7FB2E5", "#2F6DA8", "documents document docs doc papers letters notes reports"),
        new("money", "Money", "\uE8C7", "#F2B93B", "#8F6400", "money invoices invoice bills receipts finance finances bank banking tax taxes budget accounting salary insurance"),
        new("downloads", "Downloads", "\uE896", "#8BD17C", "#2F7D32", "downloads download"),
        new("pictures", "Pictures", "\uE8B9", "#C792EA", "#7B3FB5", "pictures picture photos photo images image img screenshots wallpapers wallpaper camera dcim icons"),
        new("music", "Music", "\uE8D6", "#FF8FB1", "#B8326A", "music songs audio albums sounds podcasts playlists"),
        new("videos", "Videos", "\uE714", "#FF9E64", "#B8540F", "videos video movies movie films film series shows recordings clips"),
        new("games", "Games", "\uE7FC", "#F7768E", "#B3263F", "games game gaming saves steam"),
        new("books", "Books", "\uE82D", "#D9A07A", "#8A4B22", "books book ebooks library comics manuals"),
        new("school", "School", "\uE7BE", "#8FA8FF", "#3F51B5", "school university college study studies course courses lessons homework classes"),
        new("travel", "Travel", "\uE709", "#56C8E8", "#04738F", "travel trips trip holiday holidays vacation vacations flights"),
        new("family", "Family", "\uE716", "#FFB0A0", "#B0432E", "family kids children friends people"),
        new("home", "Home", "\uE80F", "#F0B070", "#9A5A10", "home house apartment garden"),
        new("desktop", "Desktop", "\uE7F4", "#6CCAC6", "#0B7A75", "desktop"),
        new("backup", "Backup", "\uE81C", "#9FC3A4", "#44704B", "backup backups archive archives old"),
        new("private", "Private", "\uE72E", "#A9B1C4", "#55607A", "private personal secret confidential passwords"),
        new("important", "Important", "\uE735", "#FFD866", "#A06800", "important favourites favorites"),
    };

    private static readonly Dictionary<string, Kind> ByWord = Kinds.SelectMany(k => k.Words.Split(' ').Select(w => (w, k))).ToDictionary(x => x.w, x => x.k);

    /// <summary>The style in use, and the icons picked by the user: folder (<see cref="AppSettings.ViewKey"/>) to kind. Set by the main window.</summary>
    internal static FolderIconStyle Style { get; private set; }
    private static IReadOnlyDictionary<string, string> _picked = new Dictionary<string, string>();

    /// <summary>True when folders look different now.</summary>
    internal static bool Use(AppSettings settings)
    {
        bool same = Style == settings.FolderIcons && _picked.Count == settings.FolderIconPicks.Count && _picked.All(p => settings.FolderIconPicks.TryGetValue(p.Key, out var k) && k == p.Value);
        (Style, _picked) = (settings.FolderIcons, new Dictionary<string, string>(settings.FolderIconPicks, StringComparer.OrdinalIgnoreCase));
        return !same;
    }

    internal static Kind ByName(string name)
    {
        for (int end = name.Length; end > 0;)
        {
            if (!char.IsLetter(name[end - 1])) { end--; continue; }
            int start = end;
            while (start > 0 && char.IsLetter(name[start - 1])) start--;
            if (ByWord.TryGetValue(name[start..end].ToLowerInvariant(), out var kind)) return kind;
            end = start;
        }
        return Plain;
    }

    /// <summary>What the user picked for this folder, or null.</summary>
    internal static Kind? Picked(string path) =>
        _picked.Count > 0 && _picked.TryGetValue(AppSettings.ViewKey(path), out var id) ? id == Plain.Id ? Plain : Kinds.FirstOrDefault(k => k.Id == id) : null;

    /// <summary>The icon of this folder, or null where Windows' (or another) icon belongs: with that style chosen, and for drives.</summary>
    /// <param name="shown">The name it is shown with, where the path has it in another form (web addresses).</param>
    internal static ImageSource? For(string path, string? shown = null)
    {
        if (Style == FolderIconStyle.Windows || path.Length == 0 || path == FolderView.ThisPC) return null;
        var name = Path.GetFileName(path.TrimEnd('\\', '/'));
        if (name.Length == 0 || Core.Web.WebFolder.Is(path) && name.Contains(':')) return null; // a drive, or the start of a web server
        return Draw(Style, Picked(path) ?? ByName(shown ?? name), Theme.IsLight);
    }

    internal static Image Image(ImageSource source, double size) => new() { Source = source, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };

    // ------------------------------------------------------------------ drawing, on a square of 24

    private const string Shape = "M2,5.2C2,4 2.9,3.2 4,3.2H9.1C9.7,3.2 10.2,3.4 10.6,3.8L12.2,5.4H20C21.1,5.4 22,6.3 22,7.4V18.6C22,19.7 21.1,20.6 20,20.6H4C2.9,20.6 2,19.7 2,18.6Z";
    private const string Front = "M2,9.6C2,8.6 2.8,7.8 3.8,7.8H20.2C21.2,7.8 22,8.6 22,9.6V18.6C22,19.7 21.1,20.6 20,20.6H4C2.9,20.6 2,19.7 2,18.6Z";
    private static readonly Dictionary<(FolderIconStyle, string, bool), ImageSource> Drawn = new();

    /// <summary>Only on the UI thread. Each is drawn once.</summary>
    internal static ImageSource Draw(FolderIconStyle style, Kind kind, bool light)
    {
        if (Drawn.TryGetValue((style, kind.Id, light), out var known)) return known;
        var colour = Parse(light ? kind.Light : kind.Dark);
        var ink = light ? Colors.White : Parse("#14161B");
        var all = new DrawingGroup();
        all.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24)))); // every icon takes the same room
        void Fill(Geometry shape, Color c) => all.Children.Add(new GeometryDrawing(Solid(c), null, shape));
        void Symbol(double x, double y, double size, Color c, double bolder)
        {
            if (kind.Glyph.Length == 0) return;
            var text = new FormattedText(kind.Glyph, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily(Theme.IconFont), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), size, Brushes.Black, 1);
            var shape = text.BuildGeometry(new Point());
            var at = shape.Bounds;
            if (at.IsEmpty) return;
            shape.Transform = new TranslateTransform(x - at.X - at.Width / 2, y - at.Y - at.Height / 2);
            all.Children.Add(new GeometryDrawing(Solid(c), bolder > 0 ? new Pen(Solid(c), bolder) : null, shape));
        }
        var folder = Geometry.Parse(Shape);
        switch (style)
        {
            case FolderIconStyle.Outline:
                var pen = new Pen(Solid(colour), 1.5) { LineJoin = PenLineJoin.Round };
                all.Children.Add(new GeometryDrawing(null, pen, folder));
                if (kind.Glyph.Length == 0) all.Children.Add(new GeometryDrawing(null, pen, Geometry.Parse("M2,9H22")));
                Symbol(12, 13.1, 9.5, colour, .15);
                break;
            case FolderIconStyle.TwoTone:
                Fill(folder, Mix(colour, Colors.Black, .32));
                Fill(Geometry.Parse(Front), Mix(colour, Colors.White, .12));
                Symbol(12, 14.3, 9.5, light ? Colors.White : Mix(colour, Colors.Black, .72), .35);
                break;
            case FolderIconStyle.Badge:
                var gold = Parse(light ? "#E3A827" : "#F2C14E");
                // the gap around the badge is cut out, so it fits on any background
                Geometry Cut(Geometry g) => kind.Glyph.Length == 0 ? g : Geometry.Combine(g, new EllipseGeometry(new Point(17, 16.6), 7.9, 7.9), GeometryCombineMode.Exclude, null);
                Fill(Cut(folder), Mix(gold, Colors.Black, .22));
                Fill(Cut(Geometry.Parse(Front)), gold);
                if (kind.Glyph.Length > 0) Fill(new EllipseGeometry(new Point(17, 16.6), 6.6, 6.6), colour);
                Symbol(17, 16.6, 7.6, ink, .3);
                break;
            case FolderIconStyle.Tile:
                Fill(new RectangleGeometry(new Rect(2, 2, 20, 20), 5.5, 5.5), colour);
                if (kind.Glyph.Length == 0) { var small = folder.Clone(); small.Transform = new MatrixTransform(.6, 0, 0, .6, 4.8, 4.8); Fill(small, ink); }
                Symbol(12, 12, 12.5, ink, .3);
                break;
            default:
                Fill(folder, colour);
                Symbol(12, 13.2, 10.5, ink, .35);
                break;
        }
        var image = new DrawingImage(all);
        image.Freeze();
        return Drawn[(style, kind.Id, light)] = image;
    }

    private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    private static SolidColorBrush Solid(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static Color Mix(Color a, Color b, double part)
    {
        byte Of(byte x, byte y) => (byte)Math.Round(x + (y - x) * part);
        return Color.FromRgb(Of(a.R, b.R), Of(a.G, b.G), Of(a.B, b.B));
    }
}
