using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

sealed class Tunnel : IDisposable {
    Process process;
    public int Port {get;private set;}
    public bool Exited {get{return process==null || process.HasExited;}}
    public static string Arguments(string host,string user,int port,int local){
        if(!Regex.IsMatch(host,@"\A[a-zA-Z0-9:][a-zA-Z0-9.:-]*\z") ||
           Uri.CheckHostName(host)==UriHostNameType.Unknown ||
           !Regex.IsMatch(user,@"\A[a-zA-Z0-9_][a-zA-Z0-9_.-]*\z") || port<1 || port>65535)
            throw new Exception("请检查 VPS 地址、SSH 端口和登录用户名。");
        return "-F none -N -D 127.0.0.1:"+local+" -o ExitOnForwardFailure=yes "+
            "-o PreferredAuthentications=password,keyboard-interactive -o ConnectTimeout=15 "+
            "-o ServerAliveInterval=15 -o ServerAliveCountMax=3 -p "+port+" -l "+user+" "+host;
    }
    public Tunnel(string host,string user,int port,int avoid){
        var listener=new TcpListener(IPAddress.Loopback,0);
        try{
            listener.Start();
            Port=((IPEndPoint)listener.LocalEndpoint).Port;
            if(Port==avoid)throw new Exception("端口冲突，请重试。");
        }finally{listener.Stop();}
        var exe=Path.Combine(Environment.SystemDirectory,"OpenSSH","ssh.exe");
        if(!File.Exists(exe))throw new Exception("未找到 Windows OpenSSH 客户端。");
        process=Process.Start(new ProcessStartInfo(exe,Arguments(host.Trim(),user.Trim(),port,Port)){
            UseShellExecute=false,CreateNoWindow=false,WorkingDirectory=Environment.SystemDirectory
        });
    }
    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(IntPtr ptr,ref int size,bool sort,int family,int table,int reserved);
    // TCP_TABLE_OWNER_PID_LISTENER, IPv4. Only trust our own ssh.exe.
    public static bool Owns(int pid,int port){
        int size=0;
        GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,3,0);
        IntPtr ptr=Marshal.AllocHGlobal(size+4096);
        try{
            size+=4096;
            uint result=GetExtendedTcpTable(ptr,ref size,false,2,3,0);
            if(result==122)return false;
            if(result!=0)throw new IOException("无法检查 SSH 监听端口，错误 "+result);
            for(int i=0;i<Marshal.ReadInt32(ptr);i++){
                int row=4+i*24;
                if(Marshal.ReadInt32(ptr,row+20)==pid && Marshal.ReadInt32(ptr,row+4)==0x0100007f &&
                   Marshal.ReadByte(ptr,row+8)*256+Marshal.ReadByte(ptr,row+9)==port)return true;
            }
            return false;
        }finally{Marshal.FreeHGlobal(ptr);}
    }
    public bool Ready{get{return !Exited && Owns(process.Id,Port);}}
    public void Dispose(){
        if(process==null)return;
        try{if(!process.HasExited)process.Kill();}
        catch(InvalidOperationException){}
        finally{process.Dispose();process=null;}
    }
}
