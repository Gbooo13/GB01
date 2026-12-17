using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Collections.Generic;

class Gateway : IDisposable {
    readonly string host, user, password;
    readonly int port;
    TcpListener listener;
    volatile bool stopped;
    ConcurrentDictionary<TcpClient,bool> active=new ConcurrentDictionary<TcpClient,bool>();
    public Action<string> Report=delegate{};
    public Gateway(string h,int p,string u,string w) {
        host=h.Trim(); port=p; user=u; password=w;
        if(Uri.CheckHostName(host)==UriHostNameType.Unknown || port<1 || port>65535)
            throw new Exception("请检查服务器地址和端口，只填写域名或 IP。");
        if((u.Length==0)!=(w.Length==0) || Encoding.UTF8.GetByteCount(u)>255 || Encoding.UTF8.GetByteCount(w)>255)
            throw new Exception("账号和密码需同时填写或留空，各限 255 字节。");
    }
    static byte[] Read(Stream s,int n) {
        byte[] b=new byte[n];
        for(int i=0;i<n;) {int r=s.Read(b,i,n-i); if(r==0) throw new IOException("连接已断开"); i+=r;}
        return b;
    }
    static void Send(Stream s,params byte[] b){s.Write(b,0,b.Length);}
    static void Field(Stream s,string str){
        byte[] b=Encoding.UTF8.GetBytes(str);
        if(b.Length>255)throw new IOException("地址过长");
        s.WriteByte((byte)b.Length); Send(s,b);
    }
    void Track(TcpClient c){
        active[c]=true;
        if(stopped){Release(c);throw new ObjectDisposedException("Gateway");}
        c.ReceiveTimeout=c.SendTimeout=12000;
    }
    void Release(TcpClient c){bool b;active.TryRemove(c,out b);c.Close();}
    NetworkStream Open(TcpClient c,string dest,int dp) {
        Track(c);
        var task=c.ConnectAsync(host,port);
        if(!task.Wait(10000))throw new IOException("服务器连接超时");
        var s=c.GetStream();
        byte method=(byte)(user.Length==0?0:2);
        Send(s,5,1,method);
        var b=Read(s,2);
        if(b[0]!=5 || b[1]!=method)throw new IOException("SOCKS5 认证方式不匹配");
        if(method==2){
            s.WriteByte(1);Field(s,user);Field(s,password);
            b=Read(s,2);
            if(b[0]!=1 || b[1]!=0)throw new IOException("账号或密码错误");
        }
        if(dest==null)return s;
        IPAddress ip;
        if(IPAddress.TryParse(dest,out ip)){
            Send(s,5,1,0,(byte)(ip.AddressFamily==AddressFamily.InterNetwork?1:4));
            Send(s,ip.GetAddressBytes());
        }else{Send(s,5,1,0,3);Field(s,dest);}
        Send(s,(byte)(dp>>8),(byte)dp);
        b=Read(s,4);
        if(b[0]!=5 || b[1]!=0)throw new IOException("SOCKS5 目标连接失败，代码 "+b[1]);
        int n=b[3]==1?4:b[3]==4?16:b[3]==3?Read(s,1)[0]:0;
        if(n==0)throw new IOException("无效响应");
        Read(s,n+2);return s;
    }
    public void Test(){var c=new TcpClient(AddressFamily.InterNetworkV6);c.Client.DualMode=true;try{Open(c,null,0);}finally{Release(c);}}
    public void Start(int p){
        listener=new TcpListener(IPAddress.Loopback,p);
        listener.ExclusiveAddressUse=true;listener.Start();Accept();
    }
    async void Accept(){
        while(!stopped){
            try{
                var c=await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                if(active.Count>=512){c.Close();continue;}
                Dispatch(c);
            }catch(Exception e){if(!stopped)Report(e.Message);break;}
        }
    }
    void Dispatch(TcpClient c){Task.Run(()=>Handle(c));}
    async Task Handle(TcpClient local){
        var remote=new TcpClient(AddressFamily.InterNetworkV6);remote.Client.DualMode=true;bool started=false;
        try{
            Track(local);var a=local.GetStream();
            var buf=new byte[32768];int i=0;
            while(true){
                int v=a.ReadByte();if(v<0)return;
                if(i==buf.Length)throw new IOException("请求头过长");
                buf[i++]=(byte)v;
                if(i>=4 && v==10 && buf[i-2]==13 && buf[i-3]==10 && buf[i-4]==13)break;
            }
            var enc=Encoding.GetEncoding(28591);
            var lines=enc.GetString(buf,0,i).Split(new[]{"\r\n"},StringSplitOptions.None);
            var parts=lines[0].Split(' ');
            bool tunnel=parts[0]=="CONNECT";
            Uri url=new Uri(tunnel?"http://"+parts[1]:parts[1]);
            if(url.Scheme!="http" || url.UserInfo!="")throw new IOException("不支持该请求");
            var b=Open(remote,url.IdnHost,url.Port);
            started=true;
            if(tunnel)Send(a,enc.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n"));
            else{
                var head=new StringBuilder(parts[0]+" "+url.PathAndQuery+" HTTP/1.1\r\nHost: "+url.Authority+"\r\n");
                for(int k=1;k<lines.Length && lines[k]!="";k++){
                    string key=lines[k].Split(':')[0].Trim().ToLowerInvariant();
                    if(key!="host" && key!="connection" && !key.StartsWith("proxy-"))head.Append(lines[k]+"\r\n");
                }
                Send(b,enc.GetBytes(head+"Connection: close\r\n\r\n"));
            }
            var up=a.CopyToAsync(b);var down=b.CopyToAsync(a);
            if(await Task.WhenAny(up,down)==up){await up;remote.Client.Shutdown(SocketShutdown.Send);}
            await down;
        }catch(Exception e){
            if(!started && !stopped){
                try{Send(local.GetStream(),Encoding.ASCII.GetBytes("HTTP/1.1 502 Bad Gateway\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"));}catch{}
                Report(e.GetBaseException().Message);
            }
        }finally{Release(local);Release(remote);}
    }
    public void Dispose(){stopped=true;if(listener!=null)listener.Stop();foreach(var c in active.Keys)Release(c);}
}

