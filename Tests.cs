using System;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Text;
using System.Threading.Tasks;
class Tests{
 static void Expect(Stream s,params byte[] data){foreach(byte b in data)if(s.ReadByte()!=b)throw new Exception("bad byte "+b);}
 static void Write(Stream s,params byte[] b){s.Write(b,0,b.Length);}
 static byte[] B(string s){return Encoding.ASCII.GetBytes(s);}
 static void Main(){
  var mock=new TcpListener(IPAddress.Loopback,0);mock.Start();
  for(int i=0;i<3;i++){
   bool auth=i!=0;
   var server=Task.Run(()=>{
    using(var c=mock.AcceptTcpClient()){
     var s=c.GetStream();c.ReceiveTimeout=4000;
     byte m=(byte)(auth?2:0);Expect(s,5,1,m);Write(s,5,m);
     if(auth){Expect(s,1,1,97,1,98);Write(s,1,(byte)(i==2?1:0));}
     if(i==2)return;
     Expect(s,5,1,0,3,9);Expect(s,B("demo.test"));
     if(auth)Expect(s,1,187);else Expect(s,0,80);
     Write(s,5,0,0,1,0,0,0,0,0,0);
     if(auth){Expect(s,B("ping"));Write(s,B("pong"));}
     else{Expect(s,B("GET /x HTTP/1.1\r\nHost: demo.test\r\nConnection: close\r\n\r\n"));Write(s,B("HTTP/1.1 200 OK\r\n\r\nhi"));}
    }
   });
   using(var g=new Gateway("127.0.0.1",((IPEndPoint)mock.LocalEndpoint).Port,auth?"a":"",auth?"b":"")){
    g.Report=Console.WriteLine;
    if(i==2){try{g.Test();throw new Exception("accepted");}catch(IOException e){Console.WriteLine(e.Message);}}
    else{
     g.Start(28719);
     using(var client=new TcpClient("127.0.0.1",28719)){
      client.ReceiveTimeout=5000;var s=client.GetStream();
      Write(s,B((auth?"CONNECT demo.test:443":"GET http://demo.test/x")+" HTTP/1.1\r\n\r\n"));
      if(auth){Expect(s,B("HTTP/1.1 200 Connection Established\r\n\r\n"));Write(s,B("ping"));Expect(s,B("pong"));}
      else Expect(s,B("HTTP/1.1 200 OK\r\n\r\nhi"));
     }
    }
    server.Wait();Console.WriteLine("PASS "+i);
   }
  }
  mock.Stop();
 }
}
