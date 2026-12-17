# SocksDesk-VPS

Windows x64 桌面代理客户端，通过 VPS 的 SSH 动态转发或已有 SOCKS5 节点提供本地 HTTP 代理。

仅转发使用该代理的 HTTP 与 HTTPS CONNECT 流量。不会修改系统代理，不覆盖所有应用或 UDP。本机其他进程也能使用监听端口。独立浏览器数据可能保留在 %TEMP%\SocksDesk 目录，退出不会自动清除。

## 编译

需要 .NET Framework 4.x 编译器。使用 VPS 模式还需安装 Windows OpenSSH 客户端。在源码目录打开 PowerShell，运行以下命令生成客户端。

```powershell
& C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /platform:x64 /target:winexe /out:SocksDesk-VPS.exe Desk.cs Gateway.cs Tunnel.cs
```

## 使用

1. 双击 SocksDesk-VPS.exe。默认“VPS · SSH 密码登录”。输入服务器公网 IP 或域名、SSH 端口（通常 22）和你平时登录 VPS 的用户名。本地 HTTP 端口默认 17890，被占用可以改。
2. 点击“连接 VPS”。首次连接先通过 VPS 服务商控制台核对 SSH 主机指纹，匹配后输入 yes 回车。密码在 OpenSSH 窗口输入，输入时没有回显。登录成功后保留窗口，可最小化。客户端不保存 SSH 密码。
3. 出现“SSH 已连接”后点击“代理打开”。在独立窗口查看出口 IP。SSH 登录成功不保证允许 TCP 转发，若网页无法访问，请确认服务器允许 SSH 动态转发。
4. 其他支持 HTTP 代理的应用可使用“复制本地地址”。先关闭独立窗口，再点“断开 VPS”。断线后需重新连接并输入密码。
5. 右上角可切换已有 SOCKS5 节点。SSH 模式使用系统自带 OpenSSH，忽略 SSH 配置文件，自动选择本地 SOCKS 端口，不需要在 VPS 开放 SOCKS 或 HTTP 端口。

请仅在本机填写连接信息，勿将服务器地址、凭据或日志提交到仓库。
