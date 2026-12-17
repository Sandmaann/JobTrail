using System.Globalization;
using System.Text;

namespace JobTrail.Api.Tests.CoverLetters;

/// <summary>Invented layout files.</summary>
internal static class CoverLetterTestFiles
{
    /// <summary>
    /// TestSans.ttf: generated for these tests, no third-party font. Every character is a box of half the font size in
    /// width; it has ASCII, German letters and common punctuation.
    /// </summary>
    public static byte[] Font { get; } = ReadFont("TestSans.ttf");

    /// <summary>Like <see cref="Font"/>, but all characters have the same width, which PdfPig cannot embed.</summary>
    public static byte[] MonospacedFont { get; } = ReadFont("TestMono.ttf");

    /// <summary>A 2 x 1 pixel PNG.</summary>
    public static byte[] Png { get; } = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAIAAAB7QOjdAAAAC0lEQVR4nGNgAAMAAAcAAbKGrPQAAAAASUVORK5CYII=");

    /// <summary>
    /// An A4 page with a bar at the side, a title and a contact line (ASCII only). Written by hand, so that each text is
    /// one operation, as in PDFs from layout programs.
    /// </summary>
    public static byte[] Template(string title, string contact)
    {
        var content = $"0.2 0.4 0.6 rg 0 0 40 842 re f BT /F1 18 Tf 85 780 Td ({title}) Tj ET BT /F1 10 Tf 85 740 Td ({contact}) Tj ET";
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
        ];
        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xref = pdf.Length;
        pdf.Append(CultureInfo.InvariantCulture, $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        offsets.ForEach(o => pdf.Append(CultureInfo.InvariantCulture, $"{o:D10} 00000 n \n"));
        pdf.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    private static byte[] ReadFont(string name)
    {
        using var stream = typeof(CoverLetterTestFiles).Assembly.GetManifestResourceStream(name)!;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
