# Essaie l'installateur sur un vrai Windows, en cliquant, puis une vraie mise a jour, servie par ce PC. Installe Zapcut puis le desinstalle.
#   -Partie natif : premiere installation, icones au choix, mise a jour vers la fausse 9.9.9
#   -Partie ancienne -Ancien Zapcut-Setup-0.6.0.exe : la version Electron passe a la version native
# Avant : node natif/installateur.mjs 9.9.9 dist/v9, puis node natif/installateur.mjs. N'agit que sur la fenetre de l'installateur et sur les programmes du dossier de Zapcut.
param([string]$Partie = 'natif', [string]$Ancien, [string]$Dist = "$PSScriptRoot\..\..\dist")
$ErrorActionPreference = 'Stop'
$dist = (Resolve-Path $Dist).Path; $S = "$dist\essai"; New-Item -ItemType Directory $S -Force | Out-Null
$log = "$S\inst-$Partie.txt"; '' | Out-File $log -Encoding utf8
$script:mal = 0; function Dit($ok, $t) { if (-not $ok) { $script:mal++ }; $m = if ($ok) { 'OK  ' } else { 'KO  ' }; "$m$t" | Out-File $log -Append -Encoding utf8; Write-Host "$m$t" }
$dir = "$env:LOCALAPPDATA\Programs\zapcut"; $exe = "$dir\Zapcut.exe"; $un = "$dir\Uninstall Zapcut.exe"
$bureau = [Environment]::GetFolderPath('Desktop') + '\Zapcut.lnk'; $menu = [Environment]::GetFolderPath('Programs') + '\Zapcut.lnk'
$natif = "$env:APPDATA\Zapcut Natif"; $vieux = "$env:APPDATA\zapcut"; $avant = @($natif, $vieux, "$env:LOCALAPPDATA\zapcut-updater") | Where-Object { Test-Path $_ }
if ((Test-Path $dir) -or (Test-Path $bureau) -or (Test-Path $menu)) { Dit $false 'Zapcut est deja la : essai annule'; exit 1 }
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class F {
  public delegate bool E(IntPtr h, IntPtr l); [StructLayout(LayoutKind.Sequential)] public struct R { public int l, t, r, b; }
  [DllImport("user32.dll")] public static extern bool EnumWindows(E f, IntPtr l); [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, E f, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p); [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  public static string T(IntPtr h) { var s = new StringBuilder(500); GetWindowText(h, s, 500); return s.ToString(); }
  public static IntPtr Top(uint pid) { IntPtr r = IntPtr.Zero; EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h) && T(h) != "") { r = h; return false; } return true; }, IntPtr.Zero); return r; }
  public static IntPtr Enfant(IntPtr p, string t) { IntPtr r = IntPtr.Zero; EnumChildWindows(p, (h, l) => { if (IsWindowVisible(h) && T(h).Replace("&", "").Contains(t)) { r = h; return false; } return true; }, IntPtr.Zero); return r; }
}
'@
function Photo($h, $n) { $r = New-Object F+R; [void][F]::GetWindowRect($h, [ref]$r); $b = New-Object Drawing.Bitmap ($r.r - $r.l), ($r.b - $r.t); $g = [Drawing.Graphics]::FromImage($b); $dc = $g.GetHdc(); [void][F]::PrintWindow($h, $dc, 2); $g.ReleaseHdc($dc); $b.Save("$S\$n.png"); $b.Dispose() }
function Attends($cond, $s) { for ($i = 0; $i -lt $s * 4; $i++) { if (& $cond) { return $true }; Start-Sleep -Milliseconds 250 }; $false }
function Bouton($p, $t, $s = 60) { $script:hb = [IntPtr]::Zero; if (Attends { $w = [F]::Top($p.Id); if ($w -eq [IntPtr]::Zero) { return $false }; $script:hw = $w; $script:hb = [F]::Enfant($w, $t); $script:hb -ne [IntPtr]::Zero -and [F]::IsWindowEnabled($script:hb) } $s) { return $script:hb }; $v = New-Object Collections.Generic.List[string]; if ($hw) { [void][F]::EnumChildWindows($hw, [F+E]{ param($h, $l) if ([F]::IsWindowVisible($h)) { $v.Add([F]::T($h)) }; $true }, [IntPtr]::Zero) }; throw "Pas de bouton : $t. Fini : $($p.HasExited). A l'ecran : $($v -join ' / ')" }
function Clic($h) { [void][F]::PostMessage($h, 0xF5, [IntPtr]::Zero, [IntPtr]::Zero) }
function Coche($h) { [int][F]::SendMessage($h, 0xF0, [IntPtr]::Zero, [IntPtr]::Zero) -eq 1 }
function Zap { Get-Process Zapcut -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } }
function Fermer { Zap | ForEach-Object { [void]$_.CloseMainWindow() }; [void](Attends { -not (Zap) } 8); Zap | Stop-Process -Force -ErrorAction SilentlyContinue }
# Installe en cliquant. $b et $m : icones voulues. $ab et $am : cases attendues a l'ouverture.
function Installer($b, $m, $ab, $am, $n, $ouvre = $false) {
  $p = Start-Process "$dist\installateur\Zapcut-Setup.exe" -PassThru; $h = Bouton $p 'Installer'; Photo $hw "$n-1"
  $cb = Bouton $p 'bureau'; $cm = Bouton $p 'marrer'; $x = (Coche $cb), (Coche $cm); Dit ($x[0] -eq $ab -and $x[1] -eq $am) "$n : cases a l'ouverture, bureau $($x[0]), menu $($x[1])"
  if ($x[0] -ne $b) { Clic $cb }; if ($x[1] -ne $m) { Clic $cm }; Start-Sleep -Milliseconds 400; Photo $hw "$n-2"; Clic (Bouton $p 'Installer')
  $h = Bouton $p 'Fermer' 90; Photo $hw "$n-3"; if ($ouvre) { $h = Bouton $p 'Ouvrir Zapcut' }; Clic $h; Dit ($p.WaitForExit(15000) -and $p.ExitCode -eq 0) "$n : l'installateur se ferme, code $($p.ExitCode)"
  $la = Attends { Zap } $(if ($ouvre) { 30 } else { 4 }); Dit ($la -eq $ouvre) "$n : Zapcut ouvert $la, voulu $ouvre"; if ($la) { Start-Sleep 3; Fermer }
  Dit ((Test-Path $exe) -and (Test-Path $bureau) -eq $b -and (Test-Path $menu) -eq $m) "$n : installe, icone bureau $(Test-Path $bureau), menu $(Test-Path $menu)"
}
function Fumee($v) { $p = Start-Process $exe '--smoke-test' -PassThru -WorkingDirectory $env:TEMP; $f = $p.WaitForExit(45000); $r = (Get-Item $exe).VersionInfo.ProductVersion; Dit ($f -and $p.ExitCode -eq 0 -and $r -like "$v*") "Zapcut $r demarre, code $($p.ExitCode)" }
function Desinstaller { Fermer; $p = Start-Process $un '/currentuser /S' -PassThru; [void](Attends { -not (Test-Path $exe) -and -not (Test-Path $menu) -and -not (Test-Path $bureau) } 45); Start-Sleep 1; $k = Get-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\* | Where-Object { $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -like 'Zapcut*' }; Dit (-not (Test-Path $exe) -and -not (Test-Path $menu) -and -not (Test-Path $bureau) -and -not $k) 'desinstalle : programme, icones et liste de Windows' }
function Serveur { $q = Start-Process node -ArgumentList "`"$PSScriptRoot\serveur.cjs`" `"$dist\v9`"" -WindowStyle Hidden -PassThru; Start-Sleep 1; $q }
$srv = $null; $neuve = (Get-Item "$dist\installateur\Zapcut-Setup.exe").VersionInfo.ProductVersion.Trim()
try {
  if ($Partie -eq 'natif') {
    Installer $false $true $true $true 'premiere'
    $r = Get-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\* | Where-Object { $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -like 'Zapcut*' }; Dit ($r.Publisher -ceq 'mede') "dans Windows : $($r.DisplayName), editeur $($r.Publisher), $([int]($r.EstimatedSize / 1024)) Mo"
    Fumee $neuve
    Installer $true $false $false $true 'seconde' $true
    $srv = Serveur; Start-Process $exe '--update-test=8055' -WorkingDirectory $env:TEMP
    $ok = Attends { try { (Get-Item $exe).VersionInfo.ProductVersion -like '9.9.9*' } catch { $false } } 90; Dit $ok "mise a jour $neuve vers 9.9.9 toute seule"
    Dit (Attends { Zap } 40) 'Zapcut se rouvre apres la mise a jour'; Start-Sleep 3; Fermer; Dit ((Test-Path $bureau) -and -not (Test-Path $menu)) 'icones gardees comme choisies'
    Fumee '9.9.9'; Desinstaller
  } else {
    $p = Start-Process "$Ancien" '/S' -PassThru; Dit (Attends { (Test-Path $exe) -and (Test-Path $menu) -and (Test-Path $un) } 90) "ancienne version installee : $((Get-Item $exe).VersionInfo.ProductVersion)"; [void]$p.WaitForExit(60000); Remove-Item $bureau
    $srv = Serveur; Set-Content "$dir\resources\app-update.yml" "provider: generic`nurl: http://127.0.0.1:8055/`nupdaterCacheDirName: zapcut-updater"; Start-Process $exe '--update-test' -WorkingDirectory $S
    $ok = Attends { try { (Get-Item $exe).VersionInfo.ProductVersion -like '9.9.9*' } catch { $false } } 100; Dit $ok 'la 0.6.0 passe a la version native par sa propre mise a jour'
    Start-Sleep 4; Dit ((Test-Path "$dir\coreclr.dll") -and -not (Test-Path "$dir\resources\app.asar")) "l'ancien programme est bien remplace"; Dit ((Test-Path $menu) -and -not (Test-Path $bureau)) "l'icone enlevee du bureau ne revient pas"
    Fermer; Fumee '9.9.9'; Desinstaller
  }
} catch { Dit $false "arret : $_ ligne $($_.InvocationInfo.ScriptLineNumber)" }
finally {
  if ($srv) { Stop-Process -Id $srv.Id -Force -ErrorAction SilentlyContinue }; Fermer
  foreach ($d in $natif, $vieux, "$env:LOCALAPPDATA\zapcut-updater") { if ((Test-Path $d) -and $avant -notcontains $d) { Remove-Item $d -Recurse -Force -ErrorAction SilentlyContinue } }
}
if ($script:mal -and $env:CI) { Write-Host ("::error::" + ((Get-Content $log -Encoding UTF8) -join "%0A")) }
exit [int]($script:mal -gt 0)
