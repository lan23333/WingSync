using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WingSync {
    internal sealed class KeepWindow : Form {
        private readonly Session session;
        private readonly CheckedListBox list=new CheckedListBox {CheckOnClick=true,HorizontalScrollbar=true};
        private readonly Label status=new Label{AutoEllipsis=true};
        private readonly Button install, manager, export, refresh;
        private bool busy;
        internal KeepWindow(Session s) {
            session=s;
            Text="Wing Sync / Keep downloaded mods";
            AutoScaleMode=AutoScaleMode.Dpi;
            AutoScaleDimensions=new SizeF(96,96);
            Font=new Font("Segoe UI",10);
            ClientSize=new Size(800,406);
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;
            Place(new Label {Text="Select downloaded mods to keep",Font=new Font(Font.FontFamily,15,FontStyle.Bold)},18,14,764,33);
            Place(new Label {Text="Session downloads are not permanent installs. Pick the mods to keep, then choose one destination.\r\nKeep only mods you trust. Nothing will be enabled or added to your load order automatically."},18,54,760,58);
            Place(list,18,117,764,211);
            Place(status,18,330,764,30);
            install=Button("Install to NDIV",18,144,()=>Act(Keep.Mode.Game));
            manager=Button("Add to Manager store…",172,196,()=>Act(Keep.Mode.Manager));
            export=Button("Export ZIPs…",378,141,()=>Act(Keep.Mode.Export));
            refresh=Button("Refresh",529,108,Reload);
            var close=Button("Close",647,135,Close);
            close.DialogResult=DialogResult.Cancel;
            CancelButton=close;
            FormClosing+=(o,e)=>{if(busy)e.Cancel=true;};
            Shown+=(o,e)=>Reload();
        }
        private T Place<T>(T c,int x,int y,int w,int h) where T : Control {
            c.SetBounds(x,y,w,h);Controls.Add(c);return c;
        }
        private Button Button(string name,int x,int w,Action run) {
            var b=Place(new Button{Text=name},x,365,w,32);
            b.Click+=(o,e)=>run(); return b;
        }
        private void Lock(bool value) {
            busy=value;
            install.Enabled=manager.Enabled=export.Enabled=refresh.Enabled=list.Enabled=!value;
            UseWaitCursor=value;
        }
        private async void Reload() {
            Lock(true);
            status.Text="Reading the local download cache…";
            try {
                var choices=await Task.Factory.StartNew(()=>Keep.Downloads(session));
                list.Items.Clear();
                foreach(var d in choices) list.Items.Add(d,false);
                status.Text=choices.Length==0 ?
                    "No cached downloads. Sync an eligible mod first; existing startup mods are not listed." :
                    choices.Length+" local downloads. Selected ZIPs are verified again before installing.";
            } catch(Exception e) {status.Text=e.Message;}
            finally {Lock(false);}
        }
        private async void Act(Keep.Mode mode) {
            var entries=list.Items.Cast<Keep.Download>().ToArray();
            var selected=list.CheckedItems.Cast<Keep.Download>().Select(d=>d.digest).ToArray();
            if(selected.Length==0) {status.Text="Select at least one downloaded mod.";return;}
            string destination=session.Dir;
            if(mode!=Keep.Mode.Game) {
                using(var pick=new FolderBrowserDialog {ShowNewFolderButton=mode==Keep.Mode.Export,Description=mode==Keep.Mode.Manager ?
                    "Select the NDIV Mod Manager's configured Mods folder (typically store next to its executable), not the game mods folder." :
                    "Select a folder for ZIPs. Drag these files into the community Mod Manager to import."}) {
                    if(pick.ShowDialog(this)!=DialogResult.OK) return;
                    destination=pick.SelectedPath;
                }
            }
            Lock(true);
            status.Text="Checking destination and dependencies…";
            try {
                var approved=await Task.Factory.StartNew(()=>Keep.Resolve(session,destination,mode,selected));
                var mods=approved.Select(k=>entries.FirstOrDefault(x=>x.digest==k)).ToArray();
                if(mods.Any(d=>d==null)) {
                    status.Text="Downloads changed. Refresh and review again.";return;
                }
                string next=mode==Keep.Mode.Game?
                    "Exit NDIV before installing; after restart, enable the mods and dependencies in the game's MODS menu." :
                    mode==Keep.Mode.Manager ?
                    "Refresh the manager, then use its profile to select these mods. Enable them in the game's MODS menu as needed." :
                    "Drag all of these ZIPs into your community Mod Manager. This does not install them into the game.";
                using(var confirm=new Form {
                    Text="Confirm permanent action",StartPosition=FormStartPosition.CenterParent,
                    FormBorderStyle=FormBorderStyle.FixedDialog,ClientSize=new Size(730,326),
                    ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false,Font=Font
                }) {
                    var text=new TextBox {Multiline=true,ReadOnly=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,
                        Text="Destination: "+destination+"\r\n\r\n"+String.Join("\r\n",mods.Select(d=>d.ToString()))+"\r\n\r\n"+next+
                            "\r\n\r\nExisting non-identical mods are never replaced. Only continue if you trust the selected mods."};
                    text.SetBounds(16,12,698,252);
                    var yes=new Button{Text=mode==Keep.Mode.Export?"Export these ZIPs":"Keep these mods",DialogResult=DialogResult.OK};
                    var no=new Button{Text="Cancel",DialogResult=DialogResult.Cancel};
                    yes.SetBounds(478,276,146,36);no.SetBounds(632,276,82,36);
                    confirm.Controls.AddRange(new Control[]{text,yes,no});
                    confirm.AcceptButton=no;confirm.CancelButton=no;
                    if(confirm.ShowDialog(this)!=DialogResult.OK) {status.Text="Nothing changed.";return;}
                }
                status.Text="Verifying ZIPs and writing new files…";
                var result=await Task.Factory.StartNew(()=>Keep.Install(session,destination,mode,approved));
                status.Text=result.written+" saved, "+result.existing+" identical already present. No settings changed.";
                MessageBox.Show(this,status.Text+"\r\n\r\n"+next,"Wing Sync",MessageBoxButtons.OK,MessageBoxIcon.Information);
            } catch(Exception e) {
                status.Text=e.Message;
                MessageBox.Show(this,e.Message,"Wing Sync",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            } finally {Lock(false);}
        }
    }
}
