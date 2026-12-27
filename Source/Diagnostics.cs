using System;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Threading;

namespace WingSync {
    internal enum DiagnosticEvent {
        join_started, share_started, preview_ready, preview_allowed, preview_canceled, payload_received,
        host_unavailable, package_verified, live_staged, live_applied, live_canceled,
        restart_staged, restart_started, game_exited, rollback_started, rollback_ok,
        rollback_failed, failed, canceled, matching_setup, keep_reviewed, keep_approved, keep_waiting_exit, keep_saved, keep_canceled, keep_failed, switch_restore_requested, switch_clean_restart
    }

    // Only controlled event codes and validated package IDs/size are written. In particular
    // the helper's JWT-free local session identifier is not its IPC token or any room secret.
    internal sealed class Diagnostics {
        const int Capacity=128*1024;
        readonly string state,session=Guid.NewGuid().ToString("N").Substring(0,12);
        public Diagnostics(string state) {this.state=state;}
        public void Record(DiagnosticEvent kind) {Append(kind,null);}
        public void RecordTransfer(long total) {
            if(total>0 && total<=Check.MaxPack+128*1024+16)
                Append(DiagnosticEvent.payload_received,"bytes="+total.ToString(CultureInfo.InvariantCulture));
        }
        public void RecordMod(Item item) {
            if(item!=null && Check.Id(item.id) && item.size>=0 && item.size<=Check.MaxPack)
                Append(DiagnosticEvent.package_verified,"mod="+item.id+" bytes="+item.size.ToString(CultureInfo.InvariantCulture)+" digest=match");
        }
        public void Error(Exception error) {Error(DiagnosticEvent.failed,error);}
        public void Error(DiagnosticEvent kind,Exception error) {
            string code=error is OperationCanceledException?"canceled":
                error is EndOfStreamException?"transfer_incomplete":
                error is SocketException?"transport_failed":
                error is InvalidDataException && error.Message.StartsWith("Files differ from the host manifest",StringComparison.Ordinal)?"digest_mismatch":
                error is InvalidDataException?"validation_failed":
                error is UnauthorizedAccessException?"access_denied":
                error is IOException?"io_failed":"unexpected";
            Append(kind,"code="+code);
        }
        void Append(DiagnosticEvent kind,string details) {
            string line=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture)+" wing="+Check.WingVersion+" ndiv="+Check.GameVersion
                +" sync="+session+" event="+kind+(details==null?"":" "+details)+"\n";
            byte[] bytes=Check.Utf8.GetBytes(line);
            string current=Path.Combine(state,"diagnostics.log"),previous=Path.Combine(state,"diagnostics.previous.log");
            string gate=Path.Combine(state,"diagnostics.lock");
            try {
                Directory.CreateDirectory(state);
                Check.Plain(state);
                if(File.Exists(gate)) Check.Plain(gate);
                for(int attempt=0;attempt<3;attempt++) {
                    try {
                        using(var hold=new FileStream(gate,FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)) {
                            if(File.Exists(current)) {
                                Check.Plain(current);
                                long length=new FileInfo(current).Length;
                                if(length>Capacity) return;
                                if(length+bytes.Length>Capacity) {
                                    if(File.Exists(previous)) {Check.Plain(previous);File.Delete(previous);}
                                    File.Move(current,previous);
                                }
                            }
                            using(var output=new FileStream(current,FileMode.Append,FileAccess.Write,FileShare.Read)) output.Write(bytes,0,bytes.Length);
                        }
                        return;
                    } catch(IOException) {if(attempt<2) Thread.Sleep(20);}
                }
            } catch(Exception) {
                // Diagnostic failures must never interrupt a transfer, game launch, or rollback.
            }
        }
    }
}
