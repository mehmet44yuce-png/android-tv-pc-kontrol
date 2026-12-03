' TV'yi Ac — Android TV ekranini bu bilgisayarda bir pencerede acar.
' Fare ve klavye TV'yi yonetir; TV'de gercek fare oku gorunur.
' Fareyi bilgisayara geri almak icin: sol Alt tusuna bir kez basin.
'
' TV adresi su siraya gore bulunur:
'   1) komut satiri:  wscript TVyiAc.vbs 192.168.1.50
'   2) bu dosyanin yanindaki tv.txt (ilk satir)
' Hicbir siyah komut penceresi acilmaz.
Option Explicit

Dim sh, fso, klasor, ip, scr, komut
Set sh = CreateObject("WScript.Shell")
Set fso = CreateObject("Scripting.FileSystemObject")
klasor = fso.GetParentFolderName(WScript.ScriptFullName)

ip = ""
If WScript.Arguments.Count > 0 Then
    ip = Trim(WScript.Arguments(0))
ElseIf fso.FileExists(klasor & "\tv.txt") Then
    Dim dosya
    Set dosya = fso.OpenTextFile(klasor & "\tv.txt", 1)
    If Not dosya.AtEndOfStream Then ip = Trim(dosya.ReadLine)
    dosya.Close
End If

If ip = "" Then
    MsgBox "TV adresi yok." & vbCrLf & "Once kur.ps1'i calistirin ya da bu klasore tv.txt dosyasi koyup icine TV'nin IP adresini yazin.", vbExclamation, "TV'yi Ac"
    WScript.Quit 1
End If
If InStr(ip, ":") = 0 Then ip = ip & ":5555"

scr = ScrcpyBul()
If scr = "" Then
    MsgBox "scrcpy bulunamadi." & vbCrLf & "Once kur.ps1'i calistirin (scrcpy'yi kurar).", vbExclamation, "TV'yi Ac"
    WScript.Quit 1
End If

sh.CurrentDirectory = fso.GetParentFolderName(scr)
' Ayarlar: kucuk ve hafif goruntu (TV islemcisi yetissin, gecikme azalsin),
' ses TV'de kalsin, TV'de gercek fare oku (uhid).
komut = "cmd /c """"" & scr & """ --tcpip=" & ip & _
        " --no-audio --max-size=1024 --video-bit-rate=3M --max-fps=30" & _
        " --mouse=uhid --window-title=TV"""
WScript.Quit sh.Run(komut, 0, False)

' scrcpy.exe'yi bulur: once bu klasordeki scrcpy\ alt klasoru,
' sonra winget'in kurdugu en yeni surum.
Function ScrcpyBul()
    ScrcpyBul = ""
    If fso.FileExists(klasor & "\scrcpy\scrcpy.exe") Then
        ScrcpyBul = klasor & "\scrcpy\scrcpy.exe"
        Exit Function
    End If
    Dim paketler, p, s, enIyi
    paketler = sh.ExpandEnvironmentStrings("%LOCALAPPDATA%") & "\Microsoft\WinGet\Packages"
    If Not fso.FolderExists(paketler) Then Exit Function
    enIyi = ""
    For Each p In fso.GetFolder(paketler).SubFolders
        If LCase(Left(p.Name, 17)) = "genymobile.scrcpy" Then
            For Each s In p.SubFolders
                If fso.FileExists(s.Path & "\scrcpy.exe") Then
                    If s.Name > enIyi Then
                        enIyi = s.Name
                        ScrcpyBul = s.Path & "\scrcpy.exe"
                    End If
                End If
            Next
        End If
    Next
End Function
