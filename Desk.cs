using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;
class Desk:Form{
    TextBox host,port,user,pass,local;
    Label status;
    Button start,test,open,copy;
    ComboBox browser,mode;
    Label userLabel,passLabel;
    Tunnel tunnel;
    Timer monitor=new Timer { Interval=500 };
    bool SSH {get{return mode.SelectedIndex==0;}}
    Gateway gw;
    string profile;
    T Add<T>(T c,string title,int x,int y,int w,int h) where T:Control{
        c.Text=title;c.SetBounds(x,y,w,h);Controls.Add(c);return c;
    }
    Label Caption(string s,int x,int y,int w){return Add(new Label(),s,x,y,w,24);}
    Button Btn(string s,int x,int y,int w,EventHandler fn){
        Button b=Add(new Button(),s,x,y,w,40);
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.BackColor=Color.FromArgb(224,234,244);b.Cursor=Cursors.Hand;b.Click+=fn;return b;
    }
    public Desk(){
        Text="SocksDesk";Font=new Font("Microsoft YaHei UI",10);
        BackColor=Color.FromArgb(247,249,252);ForeColor=Color.FromArgb(29,48,71);
        ClientSize=new Size(500,495);FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        Add(new Label(),"SocksDesk",24,16,300,40).Font=new Font("Segoe UI",19,FontStyle.Bold);
        mode=Add(new ComboBox(),"",260,24,216,32);
        mode.DropDownStyle=ComboBoxStyle.DropDownList;
        mode.Items.AddRange(new[]{"VPS  ·  SSH 密码登录","已有 SOCKS5 代理"});
        Caption("服务器 IP 或域名",24,74,300);Caption("端口",356,74,120);
        host=Add(new TextBox(),"",24,100,316,30);port=Add(new TextBox(),"1080",356,100,120,30);
        userLabel=Caption("",24,143,200);passLabel=Add(new Label(),"",258,143,218,53);
        user=Add(new TextBox(),"",24,169,218,30);pass=Add(new TextBox(),"",258,169,218,30);
        pass.UseSystemPasswordChar=true;
        Caption("本地 HTTP 端口",24,213,150);
        local=Add(new TextBox(),"17890",24,240,138,30);
        test=Btn("测试认证",176,232,134,Check);
        start=Btn("启动代理",324,232,152,Toggle);
        Caption("选择浏览器",24,301,200);
        browser=Add(new ComboBox(),"",24,330,218,32);
        browser.DropDownStyle=ComboBoxStyle.DropDownList;
        browser.Items.AddRange(new[]{"Microsoft Edge","Google Chrome"});browser.SelectedIndex=0;
        open=Btn("代理打开",258,324,218,Launch);
        open.BackColor=Color.FromArgb(20,102,176);open.ForeColor=Color.White;
        copy=Btn("复制本地地址",324,383,152,OnCopy);
        Caption("仅独立窗口和手动配置的应用使用代理",24,394,300);
        status=Add(new Label(),"就绪  ·  代理打开时自动启动服务",24,438,452,52);
        status.ForeColor=Color.Teal;
        monitor.Tick+=Poll;
        mode.SelectedIndexChanged+=delegate{
            port.Text=SSH?"22":"1080";host.Clear();user.Clear();pass.Clear();
            userLabel.Text=SSH?"SSH 登录用户名":"用户名（可选）";
            pass.Visible=!SSH;
            passLabel.Text=SSH?"密码在 SSH 窗口输入，\r\n输入时不显示字符。":"密码（可选）";
            test.Visible=!SSH;
            start.Left=SSH?176:324;start.Width=SSH?300:152;
            status.Text=SSH?"填写 VPS 地址和登录用户名，连接后再打开浏览器。":"代理打开时自动启动本地服务。";
            RefreshState();
        };
        mode.SelectedIndex=0;
    }
    void RefreshState(){
        bool idle=gw==null && tunnel==null;
        foreach(Control c in new Control[]{mode,host,port,user,pass,local})c.Enabled=idle;
        start.Text=SSH?(idle?"连接 VPS":gw==null?"取消连接":"断开 VPS"):(idle?"启动代理":"停止代理");
        copy.Enabled=gw!=null;open.Enabled=!SSH || gw!=null;
    }
    void Stop(){
        monitor.Stop();
        if(gw!=null){gw.Dispose();gw=null;}
        if(tunnel!=null){tunnel.Dispose();tunnel=null;}
        RefreshState();
    }
    void Poll(object sender,EventArgs e){
        try{
            if(tunnel.Exited){
                Stop();status.Text="SSH 已退出。请检查地址、端口、用户名和密码后重新连接。";return;
            }
            if(gw==null && tunnel.Ready){
                Begin();status.Text="SSH 已连接  ·  "+Address+"  ·  可点击代理打开";
            }
        }catch(Exception ex){Stop();status.Text=ex.GetBaseException().Message;}
    }
    Gateway Config(){return new Gateway(host.Text,int.Parse(port.Text),user.Text,pass.Text);}
    async void Check(object sender,EventArgs args){
        try{
            var g=Config();test.Enabled=open.Enabled=start.Enabled=false;status.Text="正在测试…";
            using(g){await Task.Run(()=>g.Test());}
            status.Text="SOCKS5 握手和认证成功，未测试外网访问。";
        }catch(Exception e){status.Text=e.GetBaseException().Message;}
        finally{test.Enabled=open.Enabled=start.Enabled=true;}
    }
    string Address{get{return "http://127.0.0.1:"+local.Text;}}
    void OnCopy(object sender,EventArgs a){try{Clipboard.SetText(Address);status.Text="已复制 "+Address;}catch(Exception e){status.Text=e.Message;}}
    void Begin(){
        if(gw!=null)return;
        int p=int.Parse(local.Text);if(p<1 || p>65535)throw new Exception("本地端口应在 1–65535 之间");
        local.Text=p.ToString();
        var g=SSH?new Gateway("127.0.0.1",tunnel.Port,"",""):Config();
        g.Report=msg=>{try{BeginInvoke(new Action(()=>{if(g==gw)status.Text="转发失败 · "+msg;}));}catch(InvalidOperationException){}};
        try{g.Start(p);}catch{g.Dispose();throw;}
        gw=g;profile=Guid.NewGuid().ToString("N");RefreshState();status.Text="监听中  ·  "+Address;
    }
    void Toggle(object sender,EventArgs args){
        try{
            if(gw!=null || tunnel!=null){Stop();status.Text="已停止，请关闭对应的代理浏览器窗口。";return;}
            if(!SSH){Begin();return;}
            int p=int.Parse(local.Text);
            if(p<1 || p>65535)throw new Exception("请检查本地 HTTP 端口。");
            tunnel=new Tunnel(host.Text,user.Text,int.Parse(port.Text),p);
            RefreshState();monitor.Start();
            status.Text="请在 SSH 窗口核对主机指纹并输入密码。连接后请保留该窗口。";
        }
        catch(Exception e){status.Text=e.GetBaseException().Message;}
    }
    void Launch(object sender,EventArgs args){
        try{
            bool edge=browser.SelectedIndex==0;
            string rel=edge?@"Microsoft\Edge\Application\msedge.exe":@"Google\Chrome\Application\chrome.exe";
            foreach(string root in new[]{"ProgramFiles(x86)","ProgramW6432","ProgramFiles","LOCALAPPDATA"}){
                string path=Path.Combine(Environment.GetEnvironmentVariable(root)??"",rel);
                if(!Path.IsPathRooted(path)||!File.Exists(path))continue;
                Begin();
                string dir=Path.Combine(Path.GetTempPath(),"SocksDesk",profile,edge?"Edge":"Chrome");
                Process.Start(path,"--user-data-dir=\""+dir+"\" --no-first-run --no-default-browser-check --disable-quic --proxy-server="+Address+" --new-window about:blank");
                status.Text="已请求打开 "+browser.Text+"  ·  "+Address;return;
            }
            status.Text="未在默认位置找到浏览器。";
        }catch(Exception e){status.Text=e.GetBaseException().Message;}
    }
    protected override void OnFormClosed(FormClosedEventArgs a){Stop();monitor.Dispose();base.OnFormClosed(a);}
    [STAThread] static void Main(){Application.EnableVisualStyles();Application.Run(new Desk());}
}

