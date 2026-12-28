using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using ClosedXML.Excel;

namespace CARMS.Api.Services;

public class ChartSeries
{
    public string Name { get; set; } = "";
    public string ValRef { get; set; } = "";
    public string[] Categories { get; set; } = [];
    public double[] Values { get; set; } = [];
    public string Color { get; set; } = "14B8A6";
}

public class ChartSpec
{
    public string Title { get; set; } = "";
    public (string FromCol, int FromRow, string ToCol, int ToRow) Anchor { get; set; }
    public bool Horizontal { get; set; }
    public string CatRef { get; set; } = "";
    public ChartSeries[] Series { get; set; } = [];
}

/// <summary>
/// Embeds native Excel charts into a ClosedXML-generated workbook by injecting
/// the chart/drawing parts as raw XML into the xlsx package (ClosedXML cannot
/// create charts itself).
/// </summary>
public static class ExcelChartInjector
{
    private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace Pr = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace Ct = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace Xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private static readonly XNamespace C = "http://schemas.openxmlformats.org/drawingml/2006/chart";

    public static byte[] Inject(XLWorkbook wb, string summarySheetName, ChartSpec[] charts)
    {
        using var ms = new MemoryStream();
        wb.SaveAs(ms, validate: false);
        ms.Position = 0;

        using (var zip = new ZipArchive(ms, ZipArchiveMode.Update))
        {
            // 1. locate the summary worksheet part
            var workbookXml = ReadEntry(zip, "xl/workbook.xml");
            var workbookRels = ReadEntry(zip, "xl/_rels/workbook.xml.rels");
            var sheetEl = workbookXml.Descendants(Main + "sheet")
                .First(s => (string?)s.Attribute("name") == summarySheetName);
            var rid = (string)sheetEl.Attribute(R + "id")!;
            var target = workbookRels.Descendants(Pr + "Relationship")
                .First(x => (string?)x.Attribute("Id") == rid)
                .Attribute("Target")!.Value.Replace("../", "xl/").Replace("/xl/", "xl/");
            var sheetPath = target.StartsWith("xl/") ? target : "xl/" + target;

            // 2. insert <drawing> into the worksheet xml. Schema order for
            //    CT_Worksheet: ... smartTags, drawing, ..., tableParts, extLst —
            //    so it must go BEFORE tableParts/extLst (ClosedXML always writes
            //    an empty tableParts, and appending after it triggers Excel's
            //    "we found a problem with some content" repair dialog).
            var sheetDoc = ReadEntry(zip, sheetPath);
            var drawingEl = new XElement(Main + "drawing", new XAttribute(R + "id", "rIdChart1"));
            var successor = sheetDoc.Root!.Elements()
                .FirstOrDefault(e => e.Name.LocalName is "tableParts" or "extLst");
            if (successor is not null) successor.AddBeforeSelf(drawingEl);
            else sheetDoc.Root!.Add(drawingEl);
            ReplaceEntry(zip, sheetPath, sheetDoc);

            // 3. worksheet rels → drawing
            var sheetRelsPath = sheetPath.Replace("xl/worksheets/", "xl/worksheets/_rels/") + ".rels";
            var sheetRels = zip.GetEntry(sheetRelsPath) is not null
                ? ReadEntry(zip, sheetRelsPath)
                : new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                    new XElement(Pr + "Relationships"));
            sheetRels.Root!.Add(new XElement(Pr + "Relationship",
                new XAttribute("Id", "rIdChart1"),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing"),
                new XAttribute("Target", "../drawings/drawing1.xml")));
            ReplaceEntry(zip, sheetRelsPath, sheetRels);

            // 4. drawing1.xml with one anchor per chart + drawing rels + chart parts
            var drawingRels = new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(Pr + "Relationships"));
            var drawingContent = new StringBuilder();
            drawingContent.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            drawingContent.Append($"<xdr:wsDr xmlns:xdr=\"{Xdr}\" xmlns:a=\"{A}\">");

            var contentTypes = ReadEntry(zip, "[Content_Types].xml");
            uint shapeId = 2;
            for (var i = 0; i < charts.Length; i++)
            {
                var spec = charts[i];
                var chartPath = $"xl/charts/chart{i + 1}.xml";
                ReplaceEntry(zip, chartPath, XDocument.Parse(ChartXml(spec)));

                drawingRels.Root!.Add(new XElement(Pr + "Relationship",
                    new XAttribute("Id", $"rId{i + 1}"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/chart"),
                    new XAttribute("Target", $"../charts/chart{i + 1}.xml")));

                contentTypes.Root!.Add(new XElement(Ct + "Override",
                    new XAttribute("PartName", $"/{chartPath}"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.drawingml.chart+xml")));

                drawingContent.Append(BuildAnchor(spec, shapeId++, $"rId{i + 1}", $"Chart {i + 1}"));
            }
            drawingContent.Append("</xdr:wsDr>");
            ReplaceEntry(zip, "xl/drawings/drawing1.xml", XDocument.Parse(drawingContent.ToString()));
            ReplaceEntry(zip, "xl/drawings/_rels/drawing1.xml.rels", drawingRels);

            contentTypes.Root!.Add(new XElement(Ct + "Override",
                new XAttribute("PartName", "/xl/drawings/drawing1.xml"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.drawing+xml")));
            ReplaceEntry(zip, "[Content_Types].xml", contentTypes);
        }

        return ms.ToArray();
    }

    private static XDocument ReadEntry(ZipArchive zip, string path)
    {
        using var stream = zip.GetEntry(path)!.Open();
        return XDocument.Load(stream);
    }

    private static void ReplaceEntry(ZipArchive zip, string path, XDocument doc)
    {
        zip.GetEntry(path)?.Delete();
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        doc.Save(stream);
    }

    private static string BuildAnchor(ChartSpec spec, uint shapeId, string relId, string frameName)
    {
        var (fromCol, fromRow, toCol, toRow) = spec.Anchor;
        var fc = ColumnIndex(fromCol);
        var tc = ColumnIndex(toCol);

        var sb = new StringBuilder();
        sb.Append("<xdr:twoCellAnchor editAs=\"oneCell\">");
        sb.Append($"<xdr:from><xdr:col>{fc}</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>{fromRow - 1}</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:from>");
        sb.Append($"<xdr:to><xdr:col>{tc}</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>{toRow - 1}</xdr:row><xdr:rowOff>0</xdr:rowOff></xdr:to>");
        sb.Append("<xdr:graphicFrame macro=\"\">");
        sb.Append($"<xdr:nvGraphicFramePr><xdr:cNvPr id=\"{shapeId}\" name=\"{frameName}\"/><xdr:cNvGraphicFramePr/></xdr:nvGraphicFramePr>");
        sb.Append("<xdr:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/></xdr:xfrm>");
        sb.Append($"<a:graphic><a:graphicData uri=\"http://schemas.openxmlformats.org/drawingml/2006/chart\"><c:chart xmlns:c=\"{C}\" xmlns:r=\"{R}\" r:id=\"{relId}\"/></a:graphicData></a:graphic>");
        sb.Append("</xdr:graphicFrame>");
        sb.Append("<xdr:clientData/>");
        sb.Append("</xdr:twoCellAnchor>");
        return sb.ToString();
    }

    private static string ChartXml(ChartSpec spec)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append($"<c:chartSpace xmlns:c=\"{C}\" xmlns:a=\"{A}\" xmlns:r=\"{R}\">");
        sb.Append("<c:roundedCorners val=\"0\"/>");
        sb.Append("<c:chart>");

        // chart title
        sb.Append("<c:title>");
        sb.Append("<c:tx><c:rich><a:bodyPr/><a:lstStyle/><a:p><a:pPr><a:defRPr sz=\"1100\" b=\"1\"/></a:pPr><a:r>");
        sb.Append($"<a:rPr lang=\"en-US\" sz=\"1100\" b=\"1\"/><a:t>{Escape(spec.Title)}</a:t>");
        sb.Append("</a:r></a:p></c:rich></c:tx><c:overlay val=\"0\"/></c:title>");
        sb.Append("<c:autoTitleDeleted val=\"0\"/>");

        sb.Append("<c:plotArea><c:layout/>");
        sb.Append($"<c:barChart><c:barDir val=\"{(spec.Horizontal ? "bar" : "col")}\"/><c:grouping val=\"clustered\"/><c:varyColors val=\"0\"/>");

        for (var i = 0; i < spec.Series.Length; i++)
        {
            var s = spec.Series[i];
            sb.Append($"<c:ser><c:idx val=\"{i}\"/><c:order val=\"{i}\"/>");
            sb.Append($"<c:tx><c:v>{Escape(s.Name)}</c:v></c:tx>");
            sb.Append($"<c:spPr><a:solidFill><a:srgbClr val=\"{s.Color}\"/></a:solidFill><a:ln><a:noFill/></a:ln></c:spPr>");

            sb.Append("<c:cat><c:strRef>");
            sb.Append($"<c:f>{Escape(spec.CatRef)}</c:f><c:strCache><c:ptCount val=\"{s.Categories.Length}\"/>");
            for (var j = 0; j < s.Categories.Length; j++)
                sb.Append($"<c:pt idx=\"{j}\"><c:v>{Escape(s.Categories[j])}</c:v></c:pt>");
            sb.Append("</c:strCache></c:strRef></c:cat>");

            sb.Append("<c:val><c:numRef>");
            sb.Append($"<c:f>{Escape(s.ValRef)}</c:f><c:numCache><c:formatCode>General</c:formatCode><c:ptCount val=\"{s.Values.Length}\"/>");
            for (var j = 0; j < s.Values.Length; j++)
                sb.Append($"<c:pt idx=\"{j}\"><c:v>{s.Values[j].ToString(CultureInfo.InvariantCulture)}</c:v></c:pt>");
            sb.Append("</c:numCache></c:numRef></c:val>");
            sb.Append("</c:ser>");
        }

        sb.Append("<c:gapWidth val=\"60\"/>");
        if (spec.Series.Length > 1) sb.Append("<c:overlap val=\"-20\"/>");
        sb.Append("<c:axId val=\"111111111\"/><c:axId val=\"222222222\"/>");
        sb.Append("</c:barChart>");

        sb.Append("<c:catAx><c:axId val=\"111111111\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/>");
        sb.Append($"<c:axPos val=\"{(spec.Horizontal ? "l" : "b")}\"/><c:crossAx val=\"222222222\"/></c:catAx>");
        sb.Append("<c:valAx><c:axId val=\"222222222\"/><c:scaling><c:orientation val=\"minMax\"/></c:scaling><c:delete val=\"0\"/>");
        sb.Append($"<c:axPos val=\"{(spec.Horizontal ? "b" : "l")}\"/><c:majorGridlines/><c:numFmt formatCode=\"General\" sourceLinked=\"1\"/><c:crossAx val=\"111111111\"/><c:majorUnit val=\"1\"/></c:valAx>");

        sb.Append("</c:plotArea>");
        if (spec.Series.Length > 1)
            sb.Append("<c:legend><c:legendPos val=\"b\"/><c:overlay val=\"0\"/></c:legend>");
        sb.Append("<c:plotVisOnly val=\"1\"/><c:dispBlanksAs val=\"gap\"/>");
        sb.Append("</c:chart></c:chartSpace>");
        return sb.ToString();
    }

    private static string Escape(string s) => s
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&apos;");

    private static int ColumnIndex(string letters)
    {
        var idx = 0;
        foreach (var ch in letters.ToUpperInvariant()) idx = idx * 26 + (ch - 'A' + 1);
        return idx - 1; // 0-based
    }
}
