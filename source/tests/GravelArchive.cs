using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

static class GravelArchiveTests {
    static void Add(ZipArchive zip,string name,byte[] content) {
        using (var output=zip.CreateEntry(name).Open()) output.Write(content,0,content.Length);
    }
    static bool Accept(string json,byte[] pic,string name,bool extra) {
        try {
            using (var data=new MemoryStream()) {
                using (var z=new ZipArchive(data,ZipArchiveMode.Create,true)) {
                    Add(z,"map.json",Encoding.UTF8.GetBytes(json));
                    if (pic!=null) Add(z,name,pic);
                    if (extra) Add(z,"other",new byte[]{1});
                }
                data.Position=0;
                using (var map=GravelPackage.Read(data)) return true;
            }
        } catch { return false; }
    }
    public static void Run() {
        byte[] png;
        using (var b=new Bitmap(120,120)) png=GravelPhoto.Clean(b);
        var photo=new GravelPhoto();
        foreach (var q in new[]{new Point(2,2),new Point(98,4),new Point(4,98)})
            photo.Pins.Add(new MapPin {PX=q.X,PY=q.Y,X=q.X,Z=q.Y});
        var row=new Place {Name="Bay",Site="Test",R=30,Free=true};
        string good=Encoding.UTF8.GetString(GravelPackage.Manifest("Test",photo,new[]{row}));
        const string file="picture.png";
        RunTests.Ok("Map exchange",Accept(good,png,file,false));
        RunTests.Ok("No paths",!Accept(good,png,"../picture.png",false));
        RunTests.Ok("No extra file",!Accept(good,png,file,true));
        RunTests.Ok("Missing picture",!Accept(good,null,file,false));
        RunTests.Ok("Invalid picture",!Accept(good,new byte[24],file,false));
        RunTests.Ok("Bad number",!Accept(good.Replace(",30,",",\"bad\","),png,file,false));
        RunTests.Ok("Bad radius",!Accept(good.Replace(",30,",",301,"),png,file,false));
        RunTests.Ok("Too much JSON",!Accept(good+new string(' ',GravelPackage.JsonLimit),png,file,false));
        RunTests.Ok("5000 zones",!Accept(Encoding.UTF8.GetString(GravelPackage.Manifest("Test",photo,Enumerable.Repeat(row,5000))),png,file,false));
        RunTests.Ok("Large image",!Accept(good,new byte[GravelPhoto.MaxBytes+1],file,false));
    }
}
