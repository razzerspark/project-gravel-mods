using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

class SpaceUsed {
    public string Folder;
    public long Bytes;
    public bool Present,Partial;
    public static SpaceUsed Read(string path,Func<bool> stop) {
        var result=new SpaceUsed { Folder=path };
        try {
            var root=new DirectoryInfo(path);
            var flags=File.GetAttributes(root.FullName);
            if ((flags & FileAttributes.ReparsePoint)!=0 || (flags & FileAttributes.Directory)==0) { result.Partial=true; return result; }
            result.Present=true;
            var todo=new Stack<DirectoryInfo>(); todo.Push(root);
            while (todo.Count>0) {
                if (stop()) { result.Partial=true; break; }
                try {
                    foreach (var entry in todo.Pop().EnumerateFileSystemInfos()) {
                        if (stop()) { result.Partial=true; return result; }
                        if ((entry.Attributes & FileAttributes.ReparsePoint)!=0) { result.Partial=true; continue; }
                        var dir=entry as DirectoryInfo;
                        if (dir!=null) todo.Push(dir);
                        else result.Bytes=checked(result.Bytes+((FileInfo)entry).Length);
                    }
                } catch (Exception) { result.Partial=true; }
            }
        } catch (DirectoryNotFoundException) { }
          catch (FileNotFoundException) { }
          catch (Exception) { result.Partial=true; }
        return result;
    }
}
partial class Window {
    volatile int spaceTurn;
    SpaceUsed[] spaceRows;
    void MeasureSpace() {
        int ticket=++spaceTurn;
        spaceRows=null;
        var paths=new[]{Path.Combine(Core.Set["backup"],"backups"),Files.In("reports"),Pictures.Folder,Files.In("maps")};
        ThreadPool.QueueUserWorkItem(delegate {
            var items=new SpaceUsed[4];
            for (int i=0;i<items.Length;i++) {
                items[i]=SpaceUsed.Read(paths[i],() => ticket!=spaceTurn);
                if (ticket!=spaceTurn) return;
            }
            try { BeginInvoke((Action)delegate { if (ticket==spaceTurn) { spaceRows=items; Invalidate(); } }); }
            catch (InvalidOperationException) { }
        });
    }
    void SpaceRow() {
        string[] titles={"Backups","Reports","Pictures","Maps"};
        for (int i=0;i<4;i++) {
            var item=spaceRows==null?null:spaceRows[i];
            float x=267+323*i;
            Box(x,807,317,113,12,Panel_,Edge);
            T(titles[i],bold,18,White,x+15,835,0,286);
            string amount=item==null?"Counting…":item.Partial?"Incomplete":!item.Present?"No folder":item.Bytes==0?"0 KB":Big(item.Bytes);
            N(Lang.Of(amount),bold,16,item!=null && item.Partial?Orange:Grey,x+15,880,163);
            if (item!=null && item.Present)
                Hollow("storage "+i,"OPEN",x+188,858,114,44,15,() => Safe(() => {
                    if (!Directory.Exists(item.Folder)) throw new Oops("Folder unavailable.");
                    Core.Open(item.Folder);
                }));
        }
    }
}
