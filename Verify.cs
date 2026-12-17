using System;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Windows.Forms;
using System.Linq;
class Verify {
 [STAThread] static void Main(){
  try{
   var l=new TcpListener(IPAddress.Loopback,0);l.Start();
   int port=((IPEndPoint)l.LocalEndpoint).Port;
   if(!Tunnel.Owns(Process.GetCurrentProcess().Id,port)||Tunnel.Owns(-1,port))throw new Exception("PID");
   l.Stop();
   Console.WriteLine(Tunnel.Arguments("example.com","ubuntu",2222,port));
   try{Tunnel.Arguments("x -o","ubuntu",22,port);throw new ApplicationException("invalid input");}catch(ApplicationException){throw;}catch(Exception){}
   using(var d=new Desk()){
    var mode=d.Controls.OfType<ComboBox>().First();
    if(!d.Controls.OfType<TextBox>().Any(t=>t.Text=="22"))throw new Exception("port");
    mode.SelectedIndex=1;
    if(!d.Controls.OfType<TextBox>().Any(t=>t.Text=="1080"))throw new Exception("switch");
   }
   Console.WriteLine("PASS");
  }catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
 }
}
