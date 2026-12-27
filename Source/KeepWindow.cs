using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WingSync {
    internal sealed class KeepWindow : Form {
        private readonly Session session;
        private readonly bool chinese;
        private readonly Color background=Color.FromArgb(16,28,41), panel=Color.FromArgb(32,50,68),
            textColor=Color.FromArgb(226,234,240), accent=Color.FromArgb(245,197,103),
            muted=Color.FromArgb(185,203,216);
        private readonly CheckedListBox list=new CheckedListBox {CheckOnClick=true,HorizontalScrollbar=true};
        private readonly Label status=new Label{AutoSize=true};
        private readonly Button install, manager, export, refresh;
        private bool busy;
        private string T(string en,string zh) {return chinese?zh:en;}
        private static bool Chinese(Session session) {
            try {
                var path=Path.Combine(session.State,"language.txt");
                if(!File.Exists(path)||new FileInfo(path).Length>32) return false;
                Check.Plain(path);
                return File.ReadAllText(path,Check.Utf8).Trim()=="zh_CN";
            } catch(IOException) {return false;}
              catch(InvalidDataException) {return false;}
              catch(UnauthorizedAccessException) {return false;}
        }
        internal KeepWindow(Session s) {
            session=s;
            chinese=Chinese(s);
            Text=T("Wing Sync / Keep downloaded mods","Wing Sync / 保留下载的 MOD");
            AutoScaleMode=AutoScaleMode.Dpi;
            AutoScaleDimensions=new SizeF(96,96);
            Font=new Font(chinese?"Microsoft YaHei UI":"Segoe UI",10);
            BackColor=background;
            ForeColor=textColor;
            var work=Screen.PrimaryScreen.WorkingArea;
            ClientSize=new Size(Math.Min(800,work.Width-48),Math.Min(510,work.Height-72));
            MinimumSize=new Size(Math.Min(490,work.Width-16),Math.Min(380,work.Height-16));
            StartPosition=FormStartPosition.CenterScreen;
            var stack=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=5};
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(stack);
            var heading=new Label {Text=T("Keep downloaded mods","保留下载的 MOD"),Font=new Font(Font.FontFamily,17,FontStyle.Bold),ForeColor=accent,AutoSize=true,Margin=new Padding(0,0,0,8)};
            stack.Controls.Add(heading,0,0);
            var help=new Label {Text=T("Select the verified downloads to keep. Only save mods you trust. Wing Sync never enables them or changes load order automatically.",
                "选择要保留的已校验下载。只保留您信任的 MOD。Wing Sync 不会自动启用 MOD 或改变加载顺序。"),AutoSize=true,ForeColor=muted,Margin=new Padding(0,0,0,10)};
            stack.Controls.Add(help,0,1);
            list.Dock=DockStyle.Fill; list.BackColor=panel; list.ForeColor=textColor; list.BorderStyle=BorderStyle.FixedSingle;
            list.Margin=new Padding(0,0,0,10);
            stack.Controls.Add(list,0,2);
            status.ForeColor=accent; status.Margin=new Padding(0,0,0,10);
            stack.Controls.Add(status,0,3);
            var actions=new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.LeftToRight,WrapContents=true,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};
            stack.Controls.Add(actions,0,4);
            install=Button(actions,T("Install to NDIV","安装到 NDIV"),()=>Act(Keep.Mode.Game),true);
            manager=Button(actions,T("Add to Manager store…","加入 MOD 管理器仓库…"),()=>Act(Keep.Mode.Manager));
            export=Button(actions,T("Export ZIPs…","导出 ZIP…"),()=>Act(Keep.Mode.Export));
            refresh=Button(actions,T("Refresh","刷新"),Reload);
            var close=Button(actions,T("Close","关闭"),Close);
            close.DialogResult=DialogResult.Cancel;
            CancelButton=close;
            Action wrap=()=>{
                var width=Math.Max(240,stack.ClientSize.Width-stack.Padding.Horizontal);
                if(help.MaximumSize.Width!=width) help.MaximumSize=new Size(width,0);
                if(status.MaximumSize.Width!=width) status.MaximumSize=new Size(width,0);
                if(actions.MaximumSize.Width!=width) actions.MaximumSize=new Size(width,0);
            };
            stack.SizeChanged+=(o,e)=>wrap();
            wrap();
            FormClosing+=(o,e)=>{if(busy)e.Cancel=true;};
            Shown+=(o,e)=>Reload();
        }
        private Button StyledButton(string name,bool primary=false) {
            var b=new Button {Text=name,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,MinimumSize=new Size(94,36),
                Padding=new Padding(9,3,9,3),Margin=new Padding(0,0,7,6),FlatStyle=FlatStyle.Flat,
                BackColor=primary?accent:panel,ForeColor=primary?background:textColor,UseVisualStyleBackColor=false};
            b.FlatAppearance.BorderColor=Color.FromArgb(82,107,122);
            b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(255,225,160):Color.FromArgb(48,72,92);
            return b;
        }
        private Button Button(FlowLayoutPanel parent,string name,Action run,bool primary=false) {
            var b=StyledButton(name,primary);
            parent.Controls.Add(b);b.Click+=(o,e)=>run();return b;
        }
        private void Lock(bool value) {
            busy=value;
            install.Enabled=manager.Enabled=export.Enabled=refresh.Enabled=list.Enabled=!value;
            if(!value && list.Items.Count==0) install.Enabled=manager.Enabled=export.Enabled=false;
            UseWaitCursor=value;
        }
        private async void Reload() {
            Lock(true);
            status.Text=T("Reading the local download cache…","正在读取本地下载缓存…");
            try {
                var choices=await Task.Factory.StartNew(()=>Keep.Downloads(session));
                list.Items.Clear();
                foreach(var d in choices) list.Items.Add(d,false);
                status.Text=choices.Length==0 ?
                    T("No cached downloads. Sync an eligible mod first; existing startup mods are not listed.","没有下载缓存。请先同步符合条件的 MOD；已有启动 MOD 不在此列表中。") :
                    T(choices.Length+" local downloads. Selected ZIPs are verified again before installing.","已找到 "+choices.Length+" 个本地下载。安装前将重新校验所选 ZIP。");
            } catch(Exception e) {status.Text=T("Could not read downloads: ","无法读取下载：")+e.Message;}
            finally {Lock(false);}
        }
        private bool Confirm(string destination,Keep.Download[] mods,Keep.Mode mode,string next) {
            var work=Screen.FromControl(this).WorkingArea;
            using(var confirm=new Form {
                Text=T("Confirm permanent action","确认永久操作"),StartPosition=FormStartPosition.CenterParent,
                FormBorderStyle=FormBorderStyle.Sizable,ClientSize=new Size(Math.Min(730,work.Width-48),Math.Min(410,work.Height-72)),
                MinimumSize=new Size(Math.Min(460,work.Width-16),Math.Min(300,work.Height-16)),
                ShowInTaskbar=false,MinimizeBox=false,Font=Font,AutoScaleMode=AutoScaleMode.Dpi,BackColor=background,ForeColor=textColor
            }) {
                var layout=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(16),ColumnCount=1,RowCount=2};
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                confirm.Controls.Add(layout);
                var detail=new TextBox {Multiline=true,ReadOnly=true,WordWrap=true,ScrollBars=ScrollBars.Vertical,Dock=DockStyle.Fill,
                    BackColor=panel,ForeColor=textColor,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(0,0,0,12),
                    Text=T("Destination: ","目标位置：")+destination+"\r\n\r\n"+String.Join("\r\n",mods.Select(d=>d.ToString()))+"\r\n\r\n"+next+
                        T("\r\n\r\nExisting non-identical mods are never replaced. Only continue if you trust the selected mods.","\r\n\r\n已有的不相同 MOD 不会被覆盖。只有信任所选 MOD 时才继续。")};
                layout.Controls.Add(detail,0,0);
                var actions=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,Margin=Padding.Empty};
                layout.Controls.Add(actions,0,1);
                var no=StyledButton(T("Cancel","取消"));no.DialogResult=DialogResult.Cancel;
                var yes=StyledButton(mode==Keep.Mode.Export?T("Export these ZIPs","导出这些 ZIP"):T("Keep these mods","保留这些 MOD"),true);yes.DialogResult=DialogResult.OK;
                actions.Controls.Add(no);actions.Controls.Add(yes);
                confirm.AcceptButton=no;confirm.CancelButton=no;
                confirm.Shown+=(o,e)=>no.Focus();
                return confirm.ShowDialog(this)==DialogResult.OK;
            }
        }
        private async void Act(Keep.Mode mode) {
            var entries=list.Items.Cast<Keep.Download>().ToArray();
            var selected=list.CheckedItems.Cast<Keep.Download>().Select(d=>d.digest).ToArray();
            if(selected.Length==0) {status.Text=T("Select at least one downloaded mod.","请至少选择一个下载的 MOD。");return;}
            string destination=session.Dir;
            if(mode!=Keep.Mode.Game) {
                using(var pick=new FolderBrowserDialog {ShowNewFolderButton=mode==Keep.Mode.Export,Description=mode==Keep.Mode.Manager ?
                    T("Select the NDIV Mod Manager's configured Mods folder (typically store next to its executable), not the game mods folder.","选择 NDIV MOD 管理器配置的 Mods 仓库目录（通常位于 EXE 旁的 store），不是游戏 mods 目录。") :
                    T("Select a folder for ZIPs. Drag these files into the community Mod Manager to import.","选择 ZIP 保存目录，然后将这些文件拖入社区 MOD 管理器导入。")}) {
                    if(pick.ShowDialog(this)!=DialogResult.OK) return;
                    destination=pick.SelectedPath;
                }
            }
            Lock(true);
            status.Text=T("Checking destination and dependencies…","正在检查目标位置和依赖…");
            try {
                var approved=await Task.Factory.StartNew(()=>Keep.Resolve(session,destination,mode,selected));
                var mods=approved.Select(k=>entries.FirstOrDefault(x=>x.digest==k)).ToArray();
                if(mods.Any(d=>d==null)) {
                    status.Text=T("Downloads changed. Refresh and review again.","下载已更改。请刷新并重新查看。");return;
                }
                string next=mode==Keep.Mode.Game?
                    T("Exit NDIV before installing; after restart, enable the mods and dependencies in the game's MODS menu.","先退出 NDIV 再安装；重启后在游戏 MODS 菜单启用 MOD 及依赖。") :
                    mode==Keep.Mode.Manager ?
                    T("Refresh the manager, then use its profile to select these mods. Enable them in the game's MODS menu as needed.","刷新管理器，在其配置中选择这些 MOD，再根据需要从游戏 MODS 菜单启用。") :
                    T("Drag all of these ZIPs into your community Mod Manager. This does not install them into the game.","将所有这些 ZIP 拖入社区 MOD 管理器。本操作不会安装到游戏。");
                if(!Confirm(destination,mods,mode,next)) {status.Text=T("Nothing changed.","未进行任何更改。");return;}
                status.Text=T("Verifying ZIPs and writing new files…","正在校验 ZIP 并写入新文件…");
                var result=await Task.Factory.StartNew(()=>Keep.Install(session,destination,mode,approved));
                status.Text=T(result.written+" saved, "+result.existing+" identical already present. No settings changed.",
                    "已保存 "+result.written+" 个，已有相同内容 "+result.existing+" 个。没有更改设置。");
                MessageBox.Show(this,status.Text+"\r\n\r\n"+next,"Wing Sync",MessageBoxButtons.OK,MessageBoxIcon.Information);
            } catch(Exception e) {
                status.Text=T("Could not complete: ","操作未完成：")+e.Message;
                MessageBox.Show(this,status.Text,"Wing Sync",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            } finally {Lock(false);}
        }
    }
}
