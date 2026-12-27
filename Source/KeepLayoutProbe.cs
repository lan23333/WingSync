using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace WingSync {
    internal static class KeepLayoutProbe {
        static IEnumerable<Control> Descendants(Control parent) {
            foreach(Control c in parent.Controls) {
                yield return c;
                foreach(var nested in Descendants(c)) yield return nested;
            }
        }
        static Rectangle InForm(Control c,Form f) {
            var bounds=c.Bounds;
            var parent=c.Parent;
            while(parent!=null && parent!=f){bounds.Offset(parent.Location);parent=parent.Parent;}
            return bounds;
        }
        [STAThread] static int Main(string[] args) {
            if(args.Length<1 || !File.Exists(Path.Combine(args[0],"wing-ui-fixture.flag")) ||
                File.Exists(Path.Combine(args[0],"NDIV.exe"))) {
                Console.Error.WriteLine("Use only a disposable UI-test fixture directory with wing-ui-fixture.flag.");
                return 2;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var session=new Session(args[0],Path.Combine(args[0],"settings.cfg"));
            var mode=args.Length>1?args[1]:"zh_CN";
            File.WriteAllText(Path.Combine(session.State,"language.txt"),mode);
            using(var form=new KeepWindow(session)) {
                form.ClientSize=new Size(620,460);
                form.CreateControl();
                form.PerformLayout();
                foreach(var c in Descendants(form)) c.PerformLayout();
                var buttons=Descendants(form).OfType<Button>().ToArray();
                bool inside=buttons.Length>=5;
                foreach(var b in buttons) {
                    var rect=InForm(b,form);
                    bool fits=rect.Left>=0 && rect.Top>=0 && rect.Right<=form.ClientSize.Width && rect.Bottom<=form.ClientSize.Height;
                    Console.WriteLine((fits?"PASS ":"FAIL ")+"button "+b.Text+" "+rect);
                    inside&=fits;
                }
                bool localized=mode=="zh_CN"?form.Text.Contains("保留") && buttons.Any(b=>b.Text.Contains("关闭")):form.Text.Contains("Keep") && buttons.Any(b=>b.Text=="Close");
                Console.WriteLine((localized?"PASS ":"FAIL ")+"Keep language "+mode);
                if(args.Length>2) {
                    using(var bitmap=new Bitmap(form.ClientSize.Width,form.ClientSize.Height)) {
                       // Native WinForms paint of this actual dialog, not a generated mockup.
                       form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                       bitmap.Save(args[2],System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                return inside&&localized?0:1;
            }
        }
    }
}