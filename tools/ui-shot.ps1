# 빌드한 앱의 창을 화면에 띄우지 않고 그려 PNG로 저장한다. CI에서 화면이 깨지지 않았는지 볼 때 쓴다.
# 거래소에는 접속하지 않는다. 사용법 (Windows PowerShell 5.1): tools\ui-shot.ps1 -App bin\Release -Out shots
param([string]$App = "bin\Release", [string]$Out = "shots")
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase

$root = Split-Path $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) ("ui-shot-" + [Guid]::NewGuid())
New-Item -ItemType Directory -Force "$work\data", $Out | Out-Null
$Out = (Resolve-Path $Out).Path
Copy-Item "$App\Poe2TradeSearch.exe*" $work
Copy-Item "$root\_POE_Data\Parser.txt", "$root\_POE_Data\AutoCheck.txt", "$root\_POE_Data\FiltersKO.txt", "$root\_POE_Data\FiltersEN.txt" "$work\data"
$utf8 = New-Object Text.UTF8Encoding($false)
$items = '{"upddate":"test","result":[{"id":"weapon","label":"weapon","entries":[{"type":"지휘관 검"}]},{"id":"accessory","label":"accessory","entries":[{"type":"루비 반지"}]},{"id":"armour","label":"armour","entries":[{"type":"속박된 샌들"}]},{"id":"currency","label":"currency","entries":[{"type":"신성한 오브"}]}]}'
foreach ($name in "ItemsKO", "ItemsEN", "StaticKO", "StaticEN") { [IO.File]::WriteAllText("$work\data\$name.txt", $items, $utf8) }

$flags = [Reflection.BindingFlags]"Instance,Static,Public,NonPublic"
$assembly = [Reflection.Assembly]::LoadFrom("$work\Poe2TradeSearch.exe")
$application = [Activator]::CreateInstance($assembly.GetType("Poe2TradeSearch.App"))
$application.InitializeComponent()
$type = $assembly.GetType("Poe2TradeSearch.WinMain")
$win = [Activator]::CreateInstance($type)

function Call($name, [object[]]$arguments = @()) {
    $method = $type.GetMethods($flags) | Where-Object { $_.Name -eq $name -and $_.GetParameters().Count -eq $arguments.Count } | Select-Object -First 1
    if (-not $method) { throw "$name 함수가 없습니다" }
    return $method.Invoke($win, $arguments)
}
function Save($name, $window = $win, $width = 500) {
    $element = $window.Content
    $window.Dispatcher.Invoke([Action] { }, [Windows.Threading.DispatcherPriority]::ApplicationIdle)
    $element.Measure((New-Object Windows.Size($width, [double]::PositiveInfinity)))
    $element.Arrange((New-Object Windows.Rect($element.DesiredSize)))
    $element.UpdateLayout()
    $window.Dispatcher.Invoke([Action] { }, [Windows.Threading.DispatcherPriority]::ApplicationIdle)
    $scale = 1.5
    $bitmap = New-Object Windows.Media.Imaging.RenderTargetBitmap([int]($element.DesiredSize.Width * $scale), [int]($element.DesiredSize.Height * $scale), (96 * $scale), (96 * $scale), [Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($element)
    $encoder = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.File]::Create("$Out\$name.png")
    $encoder.Save($stream); $stream.Close()
    Write-Host ("{0}: {1} x {2}" -f $name, $element.DesiredSize.Width, $element.DesiredSize.Height)
}
function Price([object[]]$rows, $total, $summary) {
    $tag = $type.GetNestedType("PriceTag", $flags)
    $list = [Activator]::CreateInstance([Collections.Generic.List``1].MakeGenericType($tag))
    foreach ($row in $rows) {
        $item = [Activator]::CreateInstance($tag, $true)
        $tag.GetField("Amount", $flags).SetValue($item, $row[0]); $tag.GetField("Currency", $flags).SetValue($item, $row[1])
        $list.Add($item)
    }
    Call "ShowPrice" @($list, $total, $summary) | Out-Null
    Call "SetPriceStale" @($false) | Out-Null
}

if (-not (Call "Setting")) { throw "설정을 읽지 못했습니다" }
Call "ApplyTheme" | Out-Null
$message = New-Object object[] 1
if (-not (Call "LoadData" $message)) { throw "데이터를 읽지 못했습니다: $($message[0])" }
Call "UpdateTitle" | Out-Null
$orbs = $win.FindName("cbOrbs")
"엑잘티드 오브", "신성한 오브", "카오스 오브" | ForEach-Object { $orbs.Items.Add($_) | Out-Null }
$win.FindName("tbVersion").Text = "v0.0.0"
$win.FindName("tbDataState").Text = "거래소 데이터 정상"

$sword = @"
아이템 종류: 양손검
아이템 희귀도: 희귀
승리자의 썰기
지휘관 검
--------
물리 피해: 40-60
치명타 명중 확률: 7.30%
초당 공격 횟수: 1.45
--------
요구 사항: 레벨 55
--------
아이템 레벨: 55
--------
{ 고정 속성 부여 }
무기 피해의 11% 집결
--------
{ 접두어 속성 부여 "가" (등급: 5) — 피해, 물리 }
물리 피해 11~20 추가
{ 접미어 속성 부여 "나" (등급: 2) }
모든 근접 스킬 레벨 +3
{ 접미어 속성 부여 "다" (등급: 3) }
치명타 확률 46% 증가
{ 접미어 속성 부여 "라" (등급: 2) }
물리 공격 피해의 7.52%를 마나로 흡수
"@
$prices = @(@("2", "엑잘티드 오브"), @("5", "엑잘티드 오브"), @("8", "엑잘티드 오브"), @("1", "카오스 오브"), @("2", "카오스 오브"))

Call "ItemTextParser" @($sword, $false) | Out-Null
Call "SetSearchButtonText" @($true) | Out-Null
Price $prices 55 "최저가 2 엑잘 ~ 5 카오스`n많은 가격 5 엑잘(3개)"
Save "1-rare"
if ($win.FindName("tbReqLvMax").Text -ne "55" -or $win.FindName("ckReqLv").IsChecked) { throw "착용 레벨이 잘못 채워졌습니다" }

# 접두어·접미어 묶음과 색 막대
$boots = @"
아이템 종류: 장화
아이템 희귀도: 희귀
야수의 발굽
속박된 샌들
--------
에너지 보호막: 225 (augmented)
--------
요구 사항: 레벨 65, 지능 86
--------
아이템 레벨: 82
--------
{ 고정 속성 부여 }
힘 +20(15-20)
--------
{ 접미어 속성 부여 "가" (등급: 2) }
화염 저항 +37(36-40)%
{ 접두어 속성 부여 "나" (등급: 4) }
에너지 보호막 66(56-67)% 증가
{ 접미어 속성 부여 "다" (등급: 5) }
번개 저항 +22(21-25)%
{ 접두어 속성 부여 "라" (등급: 1) }
이동 속도 35% 증가
{ 접두어 속성 부여 "마" (등급: 1) }
생명력 최대치 +143(135-149)
"@
Call "ItemTextParser" @($boots, $false) | Out-Null
Price $prices 55 "최저가 2 엑잘 ~ 5 카오스`n많은 가격 5 엑잘(3개)"
Save "7-affixes"
Call "ItemTextParser" @($sword, $false) | Out-Null

Call "SetPriceStatus" @("조건이 너무 많습니다. 옵션을 줄이거나`n거래소에서 찾기를 누르세요") | Out-Null
$win.FindName("tkPriceCount").Text = ""
Call "ShowTooManyConditions" @($true) | Out-Null
Save "2-too-many"
Call "ShowTooManyConditions" @($false) | Out-Null

Price $prices 55 "최저가 2 엑잘 ~ 5 카오스`n많은 가격 5 엑잘(3개)"
foreach ($row in "3시간 전   2 엑잘   [seller1]", "1일 전   5 엑잘   [seller2]", "2일 전   8 엑잘   [seller3]") { $win.FindName("liPrice").Items.Add($row) | Out-Null }
$win.FindName("cbPriceListTotal").Text = "3/55 검색"
Call "ToggleDetail" | Out-Null
Save "3-detail"
Call "ToggleDetail" | Out-Null

# 자동 체크된 옵션이 있을 때만 자동으로 검색한다
if (-not (Call "HasCheckedOption")) { throw "체크된 옵션을 찾지 못했습니다" }
Call "ItemTextParser" @("아이템 종류: 반지`n아이템 희귀도: 마법`n루비 반지`n--------`n요구 사항: 레벨 8`n--------`n아이템 레벨: 20", $false) | Out-Null
if (Call "HasCheckedOption") { throw "옵션이 없는 아이템에 체크가 남아 있습니다" }

Call "ItemTextParser" @("아이템 종류: 중첩 가능 화폐`n아이템 희귀도: 화폐`n신성한 오브`n--------`n중첩 개수: 3/10`n--------`n아이템에 있는 속성 부여의 수치를 무작위로 재부여합니다.", $false) | Out-Null
$win.FindName("tkPriceCount").Text = ""
Call "SetPriceStatus" @("1 신성 ≈ 210.5 엑잘 = 1 신성") | Out-Null
Call "SetPriceStale" @($false) | Out-Null
Save "4-currency"

$config = $type.GetField("mConfigData", $flags).GetValue($win)
$options = $config.GetType().GetField("Options", $flags).GetValue($config)
$options.GetType().GetField("BackgroundColor", $flags).SetValue($options, "#FFFFFF")
Call "ApplyTheme" | Out-Null
Call "ItemTextParser" @($sword, $false) | Out-Null
Price $prices 55 ""
Save "5-light"
$options.GetType().GetField("BackgroundColor", $flags).SetValue($options, "")
Call "ApplyTheme" | Out-Null

$settings = $assembly.GetType("Poe2TradeSearch.WinSetting")
$constructor = $settings.GetConstructors($flags)[0]
$values = foreach ($p in $constructor.GetParameters()) { if ($p.ParameterType.IsValueType) { , [Activator]::CreateInstance($p.ParameterType) } else { , $null } }
$settingWin = $constructor.Invoke([object[]]$values)
$settings.GetMethod("Window_Loaded", $flags).Invoke($settingWin, @($null, $null)) | Out-Null
$content = $settingWin.Content
$settingWin.Content = $null
$frame = New-Object Windows.Controls.Border
$frame.Background = $settingWin.Background
$frame.Child = $content
$settingWin.Content = $frame
Save "6-settings" $settingWin 420
Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
