using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using Marketplace.Application.Shopping;

namespace Marketplace.WebClient.Services;

internal static class SalesWorkbook
{
    public static byte[] Export(IEnumerable<Daily> rows, bool admin)
    {
        XNamespace sheet="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XNamespace doc="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace rel="http://schemas.openxmlformats.org/package/2006/relationships";
        XNamespace types="http://schemas.openxmlformats.org/package/2006/content-types";
        using var buffer=new MemoryStream();
        using(var zip=new ZipArchive(buffer,ZipArchiveMode.Create,true))
        {
            void Put(string name,XElement root)
            {
                using var stream=zip.CreateEntry(name).Open();
                root.Save(stream);
            }
            XElement Relationship(string target,string kind)=>new(rel+"Relationships",
                new XElement(rel+"Relationship",new XAttribute("Id","rId1"),new XAttribute("Type",doc.NamespaceName+"/"+kind),new XAttribute("Target",target)));
            XElement Part(string name,string type)=>new(types+"Override",new XAttribute("PartName",name),
                new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml."+type+"+xml"));
            Put("[Content_Types].xml",new XElement(types+"Types",
                new XElement(types+"Default",new XAttribute("Extension","rels"),new XAttribute("ContentType","application/vnd.openxmlformats-package.relationships+xml")),
                Part("/xl/workbook.xml","sheet.main"),Part("/xl/worksheets/sheet1.xml","worksheet")));
            Put("_rels/.rels",Relationship("xl/workbook.xml","officeDocument"));
            Put("xl/_rels/workbook.xml.rels",Relationship("worksheets/sheet1.xml","worksheet"));
            Put("xl/workbook.xml",new XElement(sheet+"workbook",new XAttribute(XNamespace.Xmlns+"r",doc),
                new XElement(sheet+"sheets",new XElement(sheet+"sheet",new XAttribute("name","Sales"),new XAttribute("sheetId",1),new XAttribute(doc+"id","rId1")))));
            XElement Text(string label)=>new(sheet+"c",new XAttribute("t","inlineStr"),new XElement(sheet+"is",new XElement(sheet+"t",label)));
            XElement Number(decimal value)=>new(sheet+"c",new XElement(sheet+"v",value.ToString(CultureInfo.InvariantCulture)));
            var data=new XElement(sheet+"sheetData",new XElement(sheet+"row",Text("Date"),Text("Orders"),Text("Revenue (VND)"),
                Text("Fees (VND)"),Text("Product views"),Text("Orders / views (%)"),admin?Text("New users"):null));
            foreach(var d in rows)
                data.Add(new XElement(sheet+"row",Text(d.Day.ToString("yyyy-MM-dd")),Number(d.Orders),Number(d.Revenue),
                    Number(d.Fees),Number(d.Visits),d.Visits==0?Text("N/A"):Number(decimal.Round(100m*d.Orders/d.Visits,2)),admin?Number(d.NewUsers):null));
            Put("xl/worksheets/sheet1.xml",new XElement(sheet+"worksheet",
                new XElement(sheet+"cols",new XElement(sheet+"col",new XAttribute("min",1),new XAttribute("max",7),new XAttribute("width",22),new XAttribute("customWidth",1))),data,
                new XElement(sheet+"autoFilter",new XAttribute("ref",(admin?"A1:G":"A1:F")+data.Elements().Count()))));
        }
        return buffer.ToArray();
    }
}
