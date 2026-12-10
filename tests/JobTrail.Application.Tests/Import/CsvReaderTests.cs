using System.Text;
using JobTrail.Application.Import;

namespace JobTrail.Application.Tests.Import;

public sealed class CsvReaderTests
{
    static CsvReaderTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    [Fact]
    public void Reads_semicolon_separated_utf8_with_bom()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("Firma;Stelle\nExample GmbH;Entwickler – Backend\n")).ToArray();

        var file = CsvReader.Read(bytes);

        Assert.Equal(["Firma", "Stelle"], file.Headers);
        var row = Assert.Single(file.Rows);
        Assert.Equal(2, row.Number);
        Assert.Equal(["Example GmbH", "Entwickler – Backend"], row.Cells);
    }

    [Fact]
    public void Reads_comma_separated_utf8_without_bom()
    {
        var file = CsvReader.Read(Encoding.UTF8.GetBytes("Firma,Ort\r\nMüller AG,Köln\r\n"));

        Assert.Equal(["Müller AG", "Köln"], file.Rows[0].Cells);
    }

    [Fact]
    public void Falls_back_to_windows_1252()
    {
        var bytes = Encoding.GetEncoding(1252).GetBytes("Firma;Notizen\nMüller AG;„Gehalt“ 80.000 €\n");

        var file = CsvReader.Read(bytes);

        Assert.Equal(["Müller AG", "„Gehalt“ 80.000 €"], file.Rows[0].Cells);
    }

    [Fact]
    public void Handles_quotes_separators_and_line_breaks_in_cells()
    {
        var text = "Firma;Notizen;Ort\n\"Example; GmbH\";\"Zeile 1\nZeile \"\"2\"\"\";Berlin\nOther AG;;Hamburg\n";

        var file = CsvReader.Read(Encoding.UTF8.GetBytes(text));

        Assert.Equal(["Example; GmbH", "Zeile 1\nZeile \"2\"", "Berlin"], file.Rows[0].Cells);
        Assert.Equal(["Other AG", "", "Hamburg"], file.Rows[1].Cells);
        Assert.Equal(3, file.Rows[1].Number);
    }

    [Fact]
    public void Detects_the_separator_from_the_header_line_only()
    {
        var file = CsvReader.Read(Encoding.UTF8.GetBytes("Firma;Notizen\nExample GmbH;a, b, c, d\n"));

        Assert.Equal(["Example GmbH", "a, b, c, d"], file.Rows[0].Cells);
    }

    [Fact]
    public void Skips_empty_lines_and_handles_a_missing_final_line_break()
    {
        var file = CsvReader.Read(Encoding.UTF8.GetBytes("Firma;Ort\n;\n\nExample GmbH;Berlin"));

        Assert.Equal(["Example GmbH", "Berlin"], Assert.Single(file.Rows).Cells);
    }

    [Fact]
    public void Empty_input_has_no_headers()
    {
        Assert.Empty(CsvReader.Read([]).Headers);
    }
}
