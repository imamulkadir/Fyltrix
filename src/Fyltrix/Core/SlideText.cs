using System.IO.Compression;
using System.Text;
using System.Xml;

namespace Fyltrix.Core;

/// <summary>One slide's text: a paragraph per entry; a table row is one paragraph with tabs between its cells.</summary>
public sealed record Slide(int Number, IReadOnlyList<string> Paragraphs);

/// <summary>Reads the text of a PowerPoint file (.pptx) without PowerPoint. The Windows preview shows slides as pictures, from which
/// nothing can be copied. The file is only read; nothing in it is run or loaded from elsewhere.</summary>
public static class SlideText
{
    private const int MaxSlides = 2000;
    private const long MaxPart = 32 * 1024 * 1024; // of one slide's XML, unpacked: a damaged or hostile file can claim any size
    private const int MaxText = 8 * 1024 * 1024;   // characters in all
    private const string P = "http://schemas.openxmlformats.org/presentationml/2006/main", A = "http://schemas.openxmlformats.org/drawingml/2006/main",
        R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static bool Supports(string path) => Path.GetExtension(path).Equals(".pptx", StringComparison.OrdinalIgnoreCase);

    /// <exception cref="InvalidDataException">Not a PowerPoint file, damaged, or protected by a password.</exception>
    public static IReadOnlyList<Slide> Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        try
        {
            using var zip = new ZipArchive(file, ZipArchiveMode.Read);
            var targets = new Dictionary<string, string>();
            using (var r = Part(zip, "ppt/_rels/presentation.xml.rels"))
                while (r.Read())
                    if (r.NodeType == XmlNodeType.Element && r.LocalName == "Relationship" && r.GetAttribute("Id") is { } id && r.GetAttribute("Target") is { } target)
                        targets[id] = target.StartsWith('/') ? target[1..] : "ppt/" + target;
            var order = new List<string>(); // as presented, which need not be the order of the file names
            using (var r = Part(zip, "ppt/presentation.xml"))
                while (r.Read())
                    if (r.NodeType == XmlNodeType.Element && r.LocalName == "sldId" && r.NamespaceURI == P && r.GetAttribute("id", R) is { } id && targets.TryGetValue(id, out var target))
                        order.Add(target);
            var slides = new List<Slide>();
            int left = MaxText;
            foreach (var name in order.Take(MaxSlides))
            {
                var text = Paragraphs(zip, name, ref left);
                slides.Add(new Slide(slides.Count + 1, text));
                if (left <= 0) break;
            }
            return slides;
        }
        catch (XmlException ex) { throw new InvalidDataException("The presentation is damaged.", ex); }
    }

    private static List<string> Paragraphs(ZipArchive zip, string name, ref int left)
    {
        var list = new List<string>();
        var text = new StringBuilder();
        StringBuilder? row = null; // inside a table row
        bool firstCell = true;
        using var r = Part(zip, name);
        while (left > 0 && r.Read())
        {
            if (r.NodeType == XmlNodeType.Element && r.LocalName == "Fallback") { r.Skip(); continue; } // the same content again, for old versions
            if (r.NamespaceURI != A) continue;
            if (r.NodeType == XmlNodeType.Element)
            {
                switch (r.LocalName)
                {
                    case "tr": row = new StringBuilder(); firstCell = true; break;
                    case "tc" when row != null: if (!firstCell) row.Append('\t'); firstCell = false; break;
                    case "br": text.Append(row == null ? '\n' : ' '); break;
                    case "t" when !r.IsEmptyElement:
                        if (r.Read() && r.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace or XmlNodeType.CDATA) { text.Append(r.Value); left -= r.Value.Length; }
                        break;
                }
            }
            else if (r.NodeType == XmlNodeType.EndElement)
            {
                if (r.LocalName == "p")
                {
                    if (row == null) { if (!string.IsNullOrWhiteSpace(text.ToString())) list.Add(text.ToString()); }
                    else { if (row.Length > 0 && row[^1] != '\t' && text.Length > 0) row.Append(' '); row.Append(text); }
                    text.Clear();
                }
                else if (r.LocalName == "tr" && row != null)
                {
                    if (!string.IsNullOrWhiteSpace(row.ToString())) list.Add(row.ToString());
                    row = null;
                }
            }
        }
        return list;
    }

    private static XmlReader Part(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name) ?? throw new InvalidDataException("This is not a PowerPoint presentation.");
        return XmlReader.Create(entry.Open(), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true, MaxCharactersInDocument = MaxPart });
    }
}
