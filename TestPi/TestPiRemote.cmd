@echo off
"C:\Windows\System32\OpenSSH\ssh.exe" -4 super8@192.168.1.126 "cd ~/TestPi && dotnet TestPi.dll"
