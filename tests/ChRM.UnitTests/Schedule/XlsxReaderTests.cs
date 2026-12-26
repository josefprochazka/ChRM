using System.IO.Compression;
using System.Text;
using ChRM.Domain.Common;
using ChRM.Infrastructure.Import;

namespace ChRM.UnitTests.Schedule;

public sealed class XlsxReaderTests
{
    private const string Ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";

    [Fact]
    public async Task First_visible_sheet_is_read_with_dates_shared_and_rich_texts()
    {
        using var file = Zip(
            ("xl/workbook.xml", $"""
                <workbook {Ns} xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>
                <sheet name="Skryty" sheetId="1" state="hidden" r:id="rId1"/><sheet name="Rozpis" sheetId="2" r:id="rId2"/></sheets></workbook>
                """),
            ("xl/_rels/workbook.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="rId1" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Target="worksheets/sheet2.xml"/></Relationships>
                """),
            ("xl/sharedStrings.xml", $"<sst {Ns}><si><t>Datum</t></si><si><r><t>Káz</t></r><r><t>ání</t></r></si></sst>"),
            ("xl/worksheets/sheet1.xml", $"<worksheet {Ns}><sheetData/></worksheet>"),
            ("xl/worksheets/sheet2.xml", $"""
                <worksheet {Ns}><sheetData>
                <row r="1"><c r="A1" t="s"><v>0</v></c><c r="C1" t="s"><v>1</v></c></row>
                <row r="2"><c r="A2" s="1"><v>46383</v></c><c r="B2" s="1"/><c r="C2" t="inlineStr"><is><t>Jan</t></is></c></row>
                <row r="3"><c r="A3" s="1"/></row>
                <row r="4"><c r="A4"><f>A2+7</f><v>46390</v></c><c r="C4"><v>12</v></c></row>
                </sheetData></worksheet>
                """));

        var rows = await new TableReader().ReadAsync(file, CancellationToken.None);

        Assert.Equal(["Datum||Kázání", "2026-12-27||Jan", "2027-01-03||12"], rows.Select(r => string.Join('|', r)));
    }

    [Fact]
    public async Task Broken_file_gives_a_readable_error()
    {
        using var file = new MemoryStream("PK\u0003\u0004 tohle neni zip"u8.ToArray());

        await Assert.ThrowsAsync<DomainException>(() => new TableReader().ReadAsync(file, CancellationToken.None));
    }

    private static MemoryStream Zip(params (string Path, string Content)[] parts)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in parts)
            {
                using var writer = new StreamWriter(zip.CreateEntry(path).Open(), Encoding.UTF8);
                writer.Write(content.Trim());
            }
        }

        stream.Position = 0;
        return stream;
    }
}
