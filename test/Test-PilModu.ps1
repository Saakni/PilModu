# PilModu doğrulama betiği: uygulamadan bağımsız olarak sistemi geri okur.
#   powercfg /q ile aktif planın AC/DC değerleri, dahili ekranın yenileme hızı,
#   WMI parlaklık, etkin Windows güç modu katmanı, güç kaynağı ve Enerji tasarrufu durumu.
# Kullanım:  .\Test-PilModu.ps1            (özet)
#            .\Test-PilModu.ps1 -Ayrinti   (her ayar için AC/DC ve orijinal planla karşılaştırma)
param([switch]$Ayrinti, [string]$Etiket = '')

$ErrorActionPreference = 'Stop'

if (-not ('PilModuTest' -as [type])) {
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class PilModuTest {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
  public struct DEVMODE { [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string dmDeviceName; public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields; public int dmPositionX, dmPositionY; public int dmDisplayOrientation, dmDisplayFixedOutput; public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate; [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string dmFormName; public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency, dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight; }
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
  [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out uint np, out uint nm);
  [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref uint np, IntPtr p, ref uint nm, IntPtr m, IntPtr t);
  [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(IntPtr p);
  [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid g);
  [StructLayout(LayoutKind.Sequential)] public struct SPS { public byte AC, Flag, Percent, SystemStatusFlag; public int LifeTime, FullLifeTime; }
  [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SPS s);
  public static SPS Guc() { SPS s; GetSystemPowerStatus(out s); return s; }
  public static string Katman() { Guid g; return PowerGetEffectiveOverlayScheme(out g) == 0 ? g.ToString() : "?"; }
  public static string DahiliEkran() {
    uint np, nm; if (GetDisplayConfigBufferSizes(2, out np, out nm) != 0) return null;
    IntPtr P = Marshal.AllocHGlobal((int)np*72), M = Marshal.AllocHGlobal((int)Math.Max(1,nm)*64);
    try { if (QueryDisplayConfig(2, ref np, P, ref nm, M, IntPtr.Zero) != 0) return null;
      for (int i=0;i<np;i++) { IntPtr p = new IntPtr(P.ToInt64()+i*72); uint tech=(uint)Marshal.ReadInt32(p,36);
        if (!(tech==0x80000000u||tech==11||tech==13||tech==6)) continue;
        IntPtr s = Marshal.AllocHGlobal(84); for (int b=0;b<84;b++) Marshal.WriteByte(s,b,0);
        Marshal.WriteInt32(s,0,1); Marshal.WriteInt32(s,4,84); Marshal.WriteInt64(s,8,Marshal.ReadInt64(p,0)); Marshal.WriteInt32(s,16,Marshal.ReadInt32(p,8));
        string ad = DisplayConfigGetDeviceInfo(s)==0 ? Marshal.PtrToStringUni(new IntPtr(s.ToInt64()+20)) : null; Marshal.FreeHGlobal(s); return ad; }
      return null; } finally { Marshal.FreeHGlobal(P); Marshal.FreeHGlobal(M); } }
  // Güç ayarı durum bildirimleri (ör. Windows 11 Enerji tasarrufu): kayıt olununca Windows anlık değeri hemen gönderir.
  public delegate uint DNCB(IntPtr ctx, uint type, IntPtr setting);
  [StructLayout(LayoutKind.Sequential)] public struct DNSP { public DNCB Callback; public IntPtr Context; }
  [DllImport("powrprof.dll")] static extern uint PowerSettingRegisterNotification(ref Guid g, uint flags, ref DNSP p, out IntPtr h);
  [DllImport("powrprof.dll")] static extern uint PowerSettingUnregisterNotification(IntPtr h);
  static volatile int sonDeger = -1;
  static uint Geri(IntPtr ctx, uint type, IntPtr s) { if (type == 0x8013 && s != IntPtr.Zero) { int len = Marshal.ReadInt32(s, 16); sonDeger = len >= 4 ? Marshal.ReadInt32(s, 20) : Marshal.ReadByte(s, 20); } return 0; }
  static readonly DNCB geriRef = Geri;
  public static int BildirimDegeri(string guid) {
    sonDeger = -1; Guid g = new Guid(guid); DNSP p = new DNSP(); p.Callback = geriRef; IntPtr h;
    if (PowerSettingRegisterNotification(ref g, 2, ref p, out h) != 0) return -2;
    for (int i = 0; i < 40 && sonDeger == -1; i++) System.Threading.Thread.Sleep(25);
    PowerSettingUnregisterNotification(h); return sonDeger; }
  public static string Mod(string dev) { DEVMODE d = new DEVMODE(); d.dmSize=(short)Marshal.SizeOf(d); if (!EnumDisplaySettings(dev,-1,ref d)) return "?"; return d.dmPelsWidth+"x"+d.dmPelsHeight+" @ "+d.dmDisplayFrequency+" Hz"; }
}
'@
}

$ayarlar = @(
    @{A='PERFBOOSTMODE';    S='54533251-82be-4824-96c1-47b60b740d00'; G='be337238-0d82-4146-a960-4f3749d470c7'},
    @{A='PROCTHROTTLEMAX';  S='54533251-82be-4824-96c1-47b60b740d00'; G='bc5038f7-23e0-4960-96da-33abaf5935ec'},
    @{A='PROCTHROTTLEMAX1'; S='54533251-82be-4824-96c1-47b60b740d00'; G='bc5038f7-23e0-4960-96da-33abaf5935ed'},
    @{A='PROCTHROTTLEMAX2'; S='54533251-82be-4824-96c1-47b60b740d00'; G='bc5038f7-23e0-4960-96da-33abaf5935ee'},
    @{A='PERFEPP';          S='54533251-82be-4824-96c1-47b60b740d00'; G='36687f9e-e3a5-4dbf-b1dc-15eb381c6863'},
    @{A='PERFEPP1';         S='54533251-82be-4824-96c1-47b60b740d00'; G='36687f9e-e3a5-4dbf-b1dc-15eb381c6864'},
    @{A='PERFEPP2';         S='54533251-82be-4824-96c1-47b60b740d00'; G='36687f9e-e3a5-4dbf-b1dc-15eb381c6865'},
    @{A='SCHEDPOLICY';      S='54533251-82be-4824-96c1-47b60b740d00'; G='93b8b6dc-0698-4d1c-9ee4-0644e900c85d'},
    @{A='SHORTSCHEDPOLICY'; S='54533251-82be-4824-96c1-47b60b740d00'; G='bae08b81-2d5e-4688-ad6a-13243356654b'},
    @{A='ESBATTTHRESHOLD';  S='de830923-a562-41af-a086-e3a2c6bad2da'; G='e69653ca-cf7f-4f05-aa73-cb833fa90ad4'},
    @{A='ESBRIGHTNESS';     S='de830923-a562-41af-a086-e3a2c6bad2da'; G='13d09884-f74e-474a-a852-b6bde8ad03a8'},
    @{A='ASPM';             S='501a4d13-42af-4429-9fd1-a8218c268e20'; G='ee12f906-d277-404b-b6da-e5fa1a576df5'},
    @{A='PERSONALITY';      S='fea3413e-7e05-4911-9a71-700331f1c294'; G='245d8541-3943-4422-b025-13a784f679b7'},
    @{A='VIDEONORMALLEVEL'; S='7516b95f-f776-4464-8c53-06167f40cc99'; G='aded5e82-b909-4619-9949-f5d71dac0bcb'}
)

function Get-AyarDegeri([string]$plan, $a) {
    # /qh: gizli ayarlar (PERFBOOSTMODE, PERFEPP vb.) yalnızca /qh ile görünür
    $o = powercfg /qh $plan $a.S $a.G 2>$null
    $ac = $null; $dc = $null
    foreach ($l in $o) {
        if ($l -match 'Current AC Power Setting Index: 0x([0-9a-fA-F]+)') { $ac = [Convert]::ToInt64($matches[1], 16) }
        if ($l -match 'Current DC Power Setting Index: 0x([0-9a-fA-F]+)') { $dc = [Convert]::ToInt64($matches[1], 16) }
    }
    [pscustomobject]@{ AC = $ac; DC = $dc }
}

$aktifSatir = (powercfg /getactivescheme) -join ''
$aktifGuid = if ($aktifSatir -match '([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})\s+\((.*)\)') { $matches[1] } else { '?' }
$aktifAd = $matches[2]
$durumYolu = Join-Path $env:LOCALAPPDATA 'PilModu\durum.json'
$durum = if (Test-Path $durumYolu) { Get-Content $durumYolu -Raw -Encoding UTF8 | ConvertFrom-Json } else { $null }
$orijinal = if ($durum -and $durum.orijinalPlan) { $durum.orijinalPlan } else { '381b4222-f694-41f0-9685-ff5bb260df2e' }

$dev = [PilModuTest]::DahiliEkran()
$parlaklik = try { (Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBrightness -ErrorAction Stop | Where-Object Active).CurrentBrightness } catch { '?' }
$guc = [PilModuTest]::Guc()
$katman = [PilModuTest]::Katman()
$ess = [PilModuTest]::BildirimDegeri('550e8400-e29b-41d4-a716-446655440000')   # GUID_ENERGY_SAVER_STATUS (Windows 11 24H2+)
$bss = [PilModuTest]::BildirimDegeri('e00958c0-c213-4ace-ac77-fecced2eeea5')   # GUID_POWER_SAVING_STATUS (eski pil tasarrufu)
$esMetni = switch ($ess) { 0 { 'kapali' } 1 { 'ACIK (standart)' } 2 { 'ACIK (yuksek tasarruf)' } default { "bilinmiyor ($ess)" } }
$esMetni += " | eski bayrak: $bss, SystemStatusFlag: $($guc.SystemStatusFlag)"
$katmanAdi = switch -Wildcard ($katman) { '961cc777*' { 'En iyi guc verimliligi' } 'ded574b5*' { 'En iyi performans' } '00000000-0000-0000-0000-000000000000' { 'Yok (Dengeli)' } default { $katman } }

$degerler = @{}
foreach ($a in $ayarlar) { $degerler[$a.A] = Get-AyarDegeri $aktifGuid $a }

$ozet = [pscustomobject][ordered]@{
    Etiket          = $Etiket
    'Aktif plan'    = $aktifAd
    'Guc kaynagi'   = if ($guc.AC -eq 1) { 'Sarj (AC)' } elseif ($guc.AC -eq 0) { 'Pil (DC)' } else { '?' }
    'Turbo DC'      = $degerler['PERFBOOSTMODE'].DC
    'IslemciMax DC' = "$($degerler['PROCTHROTTLEMAX'].DC)/$($degerler['PROCTHROTTLEMAX1'].DC)/$($degerler['PROCTHROTTLEMAX2'].DC)"
    'EPP DC'        = "$($degerler['PERFEPP'].DC)/$($degerler['PERFEPP1'].DC)/$($degerler['PERFEPP2'].DC)"
    'Sched DC'      = "$($degerler['SCHEDPOLICY'].DC)/$($degerler['SHORTSCHEDPOLICY'].DC)"
    'ES esik DC'    = $degerler['ESBATTTHRESHOLD'].DC
    'ES parlak DC'  = $degerler['ESBRIGHTNESS'].DC
    'ASPM DC'       = $degerler['ASPM'].DC
    'PlanTuru DC'   = $degerler['PERSONALITY'].DC
    'Ekran'         = if ($dev) { "$dev " + [PilModuTest]::Mod($dev) } else { 'dahili ekran yok' }
    'Parlaklik'     = $parlaklik
    'Plan parlak DC' = $degerler['VIDEONORMALLEVEL'].DC
    'Guc modu katmani' = $katmanAdi
    'Enerji tasarrufu' = $esMetni
    'PilModu sureci' = if (Get-Process PilModu -ErrorAction SilentlyContinue) { 'calisiyor' } else { 'yok' }
    'durum.aktifMod' = if ($durum) { $durum.aktifMod } else { '-' }
}
$ozet

if ($Ayrinti) {
    $satirlar = foreach ($a in $ayarlar) {
        $o = Get-AyarDegeri $orijinal $a
        $d = $degerler[$a.A]
        [pscustomobject]@{ Ayar = $a.A; 'Aktif AC' = $d.AC; 'Aktif DC' = $d.DC; 'Orijinal AC' = $o.AC; 'Orijinal DC' = $o.DC; 'AC ayni mi' = ($d.AC -eq $o.AC) }
    }
    $satirlar | Format-Table -AutoSize | Out-String

    # Tüm ayarlar (184 civarı): aktif plan ile orijinal plan arasındaki her fark
    function Get-PlanTablosu([string]$guid) {
        $sub = ''; $cur = $null; $h = @{}
        foreach ($l in (powercfg /qh $guid)) {
            if ($l -match 'Subgroup GUID: (\S+)') { $sub = $matches[1]; continue }
            if ($l -match '^\s{4}Power Setting GUID: (\S+)\s+\((.*)\)') { $cur = [pscustomobject]@{ Ad = $matches[2]; Alias = ''; AC = $null; DC = $null }; $h["$sub/$($matches[1])"] = $cur; continue }
            if ($cur -and $l -match '^\s{6}GUID Alias: (\S+)') { $cur.Alias = $matches[1] }
            if ($cur -and $l -match 'Current AC Power Setting Index: 0x(\w+)') { $cur.AC = [Convert]::ToInt64($matches[1], 16) }
            if ($cur -and $l -match 'Current DC Power Setting Index: 0x(\w+)') { $cur.DC = [Convert]::ToInt64($matches[1], 16) }
        }
        $h
    }
    if ($aktifGuid -ne $orijinal) {
        $o = Get-PlanTablosu $orijinal; $a = Get-PlanTablosu $aktifGuid
        $fark = foreach ($k in $o.Keys) {
            $ad = $(if ($o[$k].Alias) { $o[$k].Alias } else { $o[$k].Ad })
            if ($o[$k].AC -ne $a[$k].AC) { [pscustomobject]@{ Ayar = $ad; Taraf = 'AC'; Orijinal = $o[$k].AC; Aktif = $a[$k].AC } }
            if ($o[$k].DC -ne $a[$k].DC) { [pscustomobject]@{ Ayar = $ad; Taraf = 'DC'; Orijinal = $o[$k].DC; Aktif = $a[$k].DC } }
        }
        $acFark = @($fark | Where-Object Taraf -eq 'AC').Count; $dcFark = @($fark | Where-Object Taraf -eq 'DC').Count
        "Tum ayarlar: $($o.Count) | AC farki: $acFark | DC farki: $dcFark"
        $fark | Sort-Object Taraf, Ayar | Format-Table -AutoSize | Out-String
    }
}
