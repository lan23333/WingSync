using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WingSync {
    internal sealed class Window : Form {
        private readonly Session session;
        private readonly Color ink=Color.FromArgb(22,37,57), muted=Color.FromArgb(76,94,111),
            accent=Color.FromArgb(0,107,101), blue=Color.FromArgb(223,237,241);
        private readonly Panel guest=new Panel(), host=new Panel();
        private readonly Label status=new Label();
        private TextBox source, summary, address, preview, shareUrl, server;
        private Button joinTab, hostTab, start, recover, export, link, copy;
        private CheckBox everything, localOnly;
        private Plan plan;
        private Catalog prepared;
        private string digest;
        private bool working, playing, closing;
        private T Put<T>(Control parent,T widget,int x,int y,int w,int h) where T:Control {
            widget.SetBounds(x,y,w,h);
            parent.Controls.Add(widget);
            return widget;
        }
        private Label TextAt(Control parent,string value,int x,int y,int w,int size,bool bold) {
            return Put(parent,new Label {Text=value,ForeColor=bold?ink:muted,TextAlign=ContentAlignment.MiddleLeft,
                Font=new Font(Font.Name,size,bold?FontStyle.Bold:FontStyle.Regular),AutoEllipsis=true},x,y,w,28);
        }
        private TextBox Box(Control parent,int x,int y,int w,int h,bool read=false) {
            return Put(parent,new TextBox {ReadOnly=read,AutoSize=false,Multiline=h>42,ScrollBars=h>42?ScrollBars.Vertical:ScrollBars.None,
                BorderStyle=BorderStyle.FixedSingle,BackColor=Color.White,ForeColor=ink,Font=new Font(Font.Name,11)},x,y,w,h);
        }
        private Button Btn(Control parent,string title,int x,int y,int width,Action click,bool primary=false) {
            var b=Put(parent,new Button {Text=title,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                Font=new Font(Font.Name,10,FontStyle.Bold),UseVisualStyleBackColor=false},x,y,width,36);
            b.FlatAppearance.BorderSize=0;
            b.Click+=(s,e)=>click();
            Style(b,primary);
            return b;
        }
        private void Style(Button b,bool main) { b.BackColor=main?accent:blue; b.ForeColor=main?Color.White:ink; }
        public Window(Session model,string[] args) {
            session=model;
            SuspendLayout();
            AutoScaleMode=AutoScaleMode.Dpi;
            AutoScaleDimensions=new SizeF(96,96);
            Font=new Font("Segoe UI",10);
            BackColor=Color.FromArgb(244,248,250);
            ForeColor=ink;
            ClientSize=new Size(740,591);
            Text="NDIV  ·  Wing Sync";
            MaximizeBox=false;
            FormBorderStyle=FormBorderStyle.FixedSingle;
            StartPosition=FormStartPosition.CenterScreen;
            Put(this,new Panel {BackColor=accent},0,0,740,5);
            TextAt(this,"NDIV   /   Wing Sync",24,19,500,15,true);
            TextAt(this,"For NDIV "+Check.GameVersion,575,21,155,10,false);
            joinTab=Btn(this,"Join",24,61,140,()=>Tab(false));
            hostTab=Btn(this,"Host",172,61,140,()=>Tab(true));
            Btn(this,"Keep downloads",326,61,154,()=>{using(var keeper=new KeepWindow(session)) keeper.ShowDialog(this);});
            recover=Btn(this,"Restore setup",570,61,146,Recover);
            Put(this,new Panel{BackColor=blue},24,108,692,1);
            Put(this,guest,24,116,692,416);
            Put(this,host,24,116,692,416);
            TextAt(guest,"Host package",0,0,148,11,true);
            TextAt(guest,"Drop a .ndivmods file or paste a direct HTTPS link.",154,0,530,10,false);
            source=Box(guest,0,37,464,32);
            Btn(guest,"Browse…",474,35,104,Choose);
            Btn(guest,"Check",588,35,104,LoadPlan);
            source.TextChanged+=(s,e)=>{plan=null; summary.Clear();server.Clear();RefreshButtons();};
            TextAt(guest,"Changes",0,83,160,11,true);
            TextAt(guest,"Use trusted packages only. NDIV checks each mod.",181,83,510,10,false);
            summary=Box(guest,0,115,692,168,true);
            TextAt(guest,"Address",0,295,92,10,true);
            server=Box(guest,94,294,466,32,true);
            copy=Btn(guest,"Copy",570,292,122,()=>CopyText(server.Text,"Address copied. Paste it in JOIN WING."));
            TextAt(guest,"Open MULTIPLAYER → JOIN WING after launch.",0,343,460,10,false);
            TextAt(guest,"Your setup returns when NDIV closes.",0,369,450,10,false);
            start=Btn(guest,"Sync and launch",481,350,211,StartGame,true);
            start.Height=46;

            everything=Put(host,new CheckBox{Text="Include cosmetics",AutoSize=false},0,1,198,30);
            localOnly=Put(host,new CheckBox{Text="List only · Players supply the files",AutoSize=false},217,1,310,30);
            Btn(host,"Rescan",570,0,122,Prepare);
            everything.CheckedChanged+=(s,e)=>Prepare();
            localOnly.CheckedChanged+=(s,e)=>Prepare();
            TextAt(host,"Address",0,46,84,10,true);
            address=Box(host,94,45,349,32);
            TextAt(host,"Optional. Never enter a password.",452,46,240,9,false);
            preview=Box(host,0,88,692,151,true);
            TextAt(host,"Only share mods you have permission to distribute.",0,247,489,10,false);
            export=Btn(host,"Export package",511,245,181,Export,true);
            TextAt(host,"Share a link",0,296,205,11,true);
            TextAt(host,"Upload the package, then paste its HTTPS link.",209,296,480,10,false);
            shareUrl=Box(host,0,332,497,32);
            link=Btn(host,"Copy link with hash",508,330,184,Pin);
            TextAt(host,"You can also send the .ndivmods file directly. Wing Sync does not upload it.",0,373,680,10,false);
            Put(this,new Panel{BackColor=blue},24,533,692,1);
            Put(this,status,24,541,692,40);
            status.TextAlign=ContentAlignment.MiddleLeft;
            status.AutoEllipsis=true;
            status.ForeColor=accent;
            AllowDrop=source.AllowDrop=true;
            DragEventHandler drag=(s,e)=>{if(!working && !playing && e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
            DragEventHandler drop=(s,e)=>{
                var files=e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files!=null && files.Length==1 && !playing && !working) {Tab(false);source.Text=files[0];LoadPlan();}
            };
            DragEnter+=drag; DragDrop+=drop; source.DragEnter+=drag; source.DragDrop+=drop;
            FormClosing+=(s,e)=>{
                if(e.CloseReason==CloseReason.UserClosing && (working||playing)) {
                    e.Cancel=true;WindowState=FormWindowState.Minimized;
                } else closing=true;
            };
            Shown+=(s,e)=>{
                Tab(false);
                if(session.Pending) Info("An earlier session is still active. Exit NDIV, then click Restore setup.",true);
                else if(args.Length==1) {source.Text=args[0];LoadPlan();}
                else Info("Choose a package or switch to Host to create one.");
            };
            ResumeLayout(true);
        }
        private void Tab(bool asHost) {
            guest.Visible=!asHost;host.Visible=asHost;
            Style(joinTab,!asHost);Style(hostTab,asHost);
            if(asHost) Prepare(); else {RefreshButtons();Info("Select a file or paste a direct link and click Check.");}
        }
        private void RefreshButtons() {
            guest.Enabled=host.Enabled=!working;
            joinTab.Enabled=hostTab.Enabled=!working && !playing;
            recover.Enabled=!working && !playing && session.Pending;
            start.Enabled=plan!=null && !session.Pending && !playing;
            export.Enabled=prepared!=null;
            link.Enabled=digest!=null;
            copy.Enabled=server.Text.Length!=0;
            source.ReadOnly=playing;
            UseWaitCursor=working;
        }
        private void Busy(bool b) { working=b; RefreshButtons(); }
        private void Info(string text,bool error=false) {
            if(closing||IsDisposed) return;
            if(InvokeRequired) { BeginInvoke(new Action(()=>Info(text,error)));return; }
            status.Text=text;status.ForeColor=error?Color.Firebrick:accent;
        }
        private void Error(Exception ex) {
            Info(ex.Message,true);
            MessageBox.Show(this,ex.Message,"Wing Sync",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
        private void CopyText(string text,string message) {
            try {Clipboard.SetText(text);Info(message);} catch(Exception e) {Error(e);}
        }
        private void Pin() {
            try {CopyText(Package.PinnedLink(shareUrl.Text.Trim(),digest),"Link copied. Players can paste it in the Join tab.");}
            catch(Exception e) {Error(e);}
        }
        private async void Prepare() {
            if(working||playing) return;
            prepared=null;digest=null;preview.Clear();shareUrl.Clear();
            bool all=everything.Checked,send=!localOnly.Checked;
            Busy(true); Info("Reading your mod list and checking files…");
            try {
                prepared=await Task.Run(()=>session.Host(all,send));
                preview.Text=prepared.Describe();
                Info("Players must supply local-only mods. After changes, restart NDIV and rescan.");
            } catch(Exception e) {Error(e);}
            finally {Busy(false);}
        }
        private async void Export() {
            if(prepared==null) return;
            try {
                prepared.address=address.Text.Trim();
                prepared.Validate();
                using(var dialog=new SaveFileDialog {Filter="NDIV mod package|*.ndivmods",DefaultExt="ndivmods",
                    FileName="NDIV-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".ndivmods",OverwritePrompt=false}) {
                    if(dialog.ShowDialog(this)!=DialogResult.OK) return;
                    string path=dialog.FileName;
                    Check.That(!File.Exists(path),"That filename is taken. Choose another name.");
                    Busy(true);
                    digest=await Task.Run(()=>Package.Export(path,prepared));
                    shareUrl.Clear();
                    Info("Exported "+path);
                }
            } catch(Exception e) {Error(e);}
            finally {Busy(false);}
        }
        private void Choose() {
            if(playing||working) return;
            using(var dialog=new OpenFileDialog {Filter="NDIV mod package|*.ndivmods"}) {
                if(dialog.ShowDialog(this)==DialogResult.OK) {source.Text=dialog.FileName;LoadPlan();}
            }
        }
        private async void LoadPlan() {
            if(working||playing) return;
            Busy(true); plan=null; summary.Clear();server.Clear();
            string value=source.Text;
            try {
                plan=await Task.Run(()=>Package.Load(value,session,t=>Info(t)));
                summary.Text=plan.Describe(); server.Text=plan.catalog.address??"";
                Info("No changes yet. Review the list, then click Sync and launch.");
            } catch(Exception e) {Error(e);}
            finally {Busy(false);}
        }
        private async void Recover() {
            if(MessageBox.Show(this,"Restore your previous mod list and files? Wing Sync will back up any changes to the list.",
                "Restore setup",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK) return;
            Busy(true);
            try {await Task.Run(()=>session.Restore(true));Info("Previous setup restored.");}
            catch(Exception e) {Error(e);}
            finally {Busy(false);}
        }
        private async void StartGame() {
            if(working||playing||plan==null) return;
            Busy(true);Info("Applying changes…");
            bool applied=false;
            try {
                string exe=Path.Combine(session.Root,"NDIV.exe");
                Check.Plain(exe);
                await Task.Run(()=>session.Apply(plan));
                applied=true;
                using(var proc=Process.Start(new ProcessStartInfo(exe){WorkingDirectory=session.Root,UseShellExecute=false})) {
                    playing=true;Busy(false);
                    Info("NDIV is running. Open JOIN WING to join. Close NDIV to restore your setup.");
                    await Task.Run(()=>{
                        proc.WaitForExit();
                        Thread.Sleep(2500);
                        while(Process.GetProcessesByName("NDIV").Length>0) Thread.Sleep(1500);
                    });
                }
                playing=false;Busy(true); Info("NDIV closed. Restoring your setup…");
                applied=false;
                await Task.Run(()=>session.Restore());
                Info("Previous mods and load order restored. Check the package again before joining.");
            } catch(Exception e) {
                if(applied) {
                    try {session.Restore();}
                    catch(Exception restore) {Error(new IOException(e.Message+"\r\n"+restore.Message));return;}
                }
                Error(e);
            } finally {playing=false;plan=null;Busy(false);}
        }

        [STAThread]
        private static void Main(string[] args) {
            if(args.Length==1 && args[0]=="--play") {
                Environment.ExitCode=Setup.Play(Bridge.Root);
                return;
            }
            if(args.Length==1 && (args[0]=="--install" || args[0]=="--uninstall")) {
                Environment.ExitCode=Setup.Configure(Bridge.Root,args[0]=="--install");
                return;
            }
            if(args.Length==1 && args[0]=="--keep") {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try {
                    Check.That(File.Exists(Path.Combine(Bridge.Root,"NDIV.exe")),"Place the ModSync folder next to NDIV.exe.");
                    Application.Run(new KeepWindow(new Session(Bridge.Root,Bridge.Settings)));
                } catch(Exception e) {MessageBox.Show(e.Message,"Wing Sync");}
                return;
            }
            if(args.Length>0 && args[0].StartsWith("--")) {
                Environment.ExitCode=Bridge.Run(args);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool owned;
            using(var mutex=new Mutex(true,@"Local\NDIV-ModSync-079",out owned)) {
                if(!owned) {MessageBox.Show("Wing Sync is already running. Switch to its open window.");return;}
                try {
                    string root=Bridge.Root;
                    Check.That(File.Exists(Path.Combine(root,"NDIV.exe")),"Place the ModSync folder next to NDIV.exe.");
                    string cfg=Bridge.Settings;
                    Application.Run(new Window(new Session(root,cfg),args));
                } catch(Exception e) { MessageBox.Show(e.Message,"Wing Sync"); }
            }
        }
    }
}
