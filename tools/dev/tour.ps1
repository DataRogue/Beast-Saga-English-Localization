# Visit the screens of the game from code and save a picture of each (for before and after sheets).
#   tour.ps1 <part> <prefix> [-hover]    parts: char, shop, misc, gu, catch, fish, battle, dice  ->  staged\shots\<prefix>_<screen>.jpg
# Start from the first room after Continue. "catch" works once per game start; "dice" changes the map (do it last).
param([string]$part = 'char', [string]$pre = 't', [switch]$hover)
$r = Split-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -Parent
$d = $PSScriptRoot; $p = "$r\BepInEx\plugins\BS_UI_EN"
function Go { powershell -NoProfile -ExecutionPolicy Bypass -File "$d\drive.ps1" @args 2>&1 | Out-Null }
# With -hover every screen that is photographed is also swept: the dev command "hoverall" puts the pointer over
# everything that answers to it, so the logs (untranslated, glued, overflow) fill with what the tips say.
function Sweep { if (-not $hover) { return }; [IO.File]::WriteAllText("$p\dev_command.txt", "hoverall", (New-Object Text.UTF8Encoding $false)); foreach ($i in 1..80) { Start-Sleep -Milliseconds 500; if ((Get-Content "$p\dev_out.txt" -Raw -ErrorAction SilentlyContinue) -match 'hoverall done') { break } } }
function Grab($n) { powershell -NoProfile -ExecutionPolicy Bypass -File "$d\grab.ps1" "$($pre)_$n" 2>&1 | Out-Null; Sweep }
function Dev($c, $ms = 1200) { [IO.File]::WriteAllText("$p\dev_command.txt", $c, (New-Object Text.UTF8Encoding $false)); Start-Sleep -Milliseconds $ms }
function Open($m, $n, $ms = 2200) { Dev "call OpenUIManager $m"; Start-Sleep -Milliseconds $ms; Grab $n }
function Close { Dev "call OpenUIManager EscQuitPanel" 1000 }
switch ($part) {
  'give' {
    Dev "lua AwardItem('6瘅熄映红', 1); AwardItem('失踪案件卷宗', 1); AwardEquip('7无限拳套', 1); AwardKongFu('4醉八仙棍法'); AwardKongFu('1狻猊掌'); AwardKongFu('5催破'); AwardInKongFu('5九气归元功'); AwardInKongFu('7大日如来心经'); AwardKongFuSkill('5雪山天风刀势')"
    Dev "lua AwardChongPot('1虫罐-毒'); AwardChong('固定_裂金蝉'); AwardItem('蜂蜜虫饵',10); AwardItem('木钓竿',5); AwardItem('紫竹钓竿',5); AwardItem('蚯蚓鱼饵',5); AwardItem('奇珍鱼饵',5); AwardItem('铜钱', 5000)"
    Dev "lua for _,q in ipairs({'s三角债务','j寻找绝世好剑','x小丫头的生日礼物','s生病的长工','安家落户','支线给老人送货'}) do SetQuestState(q, 'active'); SetQuestEntryState(q, 1, 'active') end"
    Dev "lua UnLockTime()"
    Start-Sleep 6
  }
  'char' {
    Go "key B" "wait 1500" "click 1844 300" "wait 1500"; Grab 'attributes'
    Go "click 1844 403" "wait 1500"; Grab 'traits'
    Go "click 1844 507" "wait 1500"; Grab 'items'
    Go "click 1844 611" "wait 1500"; Grab 'equipment'
    Go "click 1844 715" "wait 1500" "click 1113 250" "wait 900" "hover 700 1000" "wait 400"; Grab 'martial'
    Go "click 700 1000" "wait 600"; Close
  }
  'shop' {
    Dev "lua OpenShop('五子寺全武功轻功3')"; Start-Sleep 2; Go "hover 1300 648" "wait 900"; Grab 'shop'
    Go "hover 960 1040" "wait 300" "click 1057 958" "wait 1200"
    Open "OpenWareHouse true false null" 'storehouse'; Close
    Dev "call OpenUIManager OpenSmith true false null"; Start-Sleep 2; Go "click 403 240" "wait 900"; Grab 'recipes'; Close
    Open "OpenSmithSkill true false" 'smithskill'; Close
    Open "OpenDissolve true false" 'meltdown'; Close
  }
  'misc' {
    Open "OpenMission true false" 'questlog'; Close
    Open "OpenTimeFast true false" 'timefast'; Close
    Open "OpenMap true false" 'map'; Close
    Open "OpenSaveData true false 0" 'saves'; Close
    Open "OpenOpenLock true false 1 1 3 3 null" 'lock'; Close
    Open "OpenItemBag true false" 'bag'; Close
    Open "OpenKungfuTypeLevelUp true false 1 1 5" 'artlevel'; Close
    Open "ShowLevelUp 3 4 2 1 1" 'levelup' 1500; Start-Sleep 3
    Dev "call OpenUIManager ShowTip2 Notice text"; Dev "lua AwardItem('蛊药', 1)" 1500; Grab 'notices'
  }
  'gu' {
    Open "OpenBeetle true false" 'gurearing' 3000; Close
    Dev "open beetle 100"; Start-Sleep 4
    foreach ($b in 1..5) { Dev "uishow Btn$b<AmbrosiaBeetleBattle/SureBtn>" 500 }
    Go "click 662 435" "wait 1200" "click 625 292" "wait 1500"; Grab 'gubattle'
    Go "click 1700 686" "wait 1200" "click 814 560" "wait 3000" "click 960 1040" "wait 1500"
  }
  'catch' {
    Dev "open gu 3"; Start-Sleep 3
    Dev "probe watch BeetleCatchUILogicResident OnClickFood"; Go "click 440 195" "wait 1000"
    Dev "call BeetleCatchUILogicResident GetEatItem"; Dev "call BeetleCatchUILogicResident RendererCatchTip"
    Grab 'gucatch'
    Dev "uishow ResultPanel<AmbrosiaBeetleCatch/ResultPanel>"; Grab 'gucatch_result'
    Dev "call BeetleCatchUILogicResident ToClose"; Start-Sleep 2
  }
  'fish' {
    Dev "probe block FishGoUILogicResident OnExitCollider"; Dev "call SaveFishData OnShowFish"; Start-Sleep 3
    Dev "call FishGoUILogicResident OpenGamePanel"; Start-Sleep 2
    Go "click 560 98" "wait 1000"; Grab 'fish_rods'
    Go "click 960 1040" "wait 600"; Dev "call FishGoUILogicResident SetJump true"; Grab 'fish'
  }
  'battle' {
    Dev "parent Battle_XCZAshouBBone hexingxiaocunzhuangCorrect/Battle"; Dev "move Battle_XCZAshouBBone Player 3 0"
    Dev "battle Battle_XCZAshouBBone+null+conversTitleSuccess+entryIdSuccess+null+conversTitleFail+entryIdFail"; Start-Sleep 9
    Grab 'battle'; Go "hover 648 55" "wait 1200"; Grab 'battle_hover'; Go "hover 960 600" "wait 300"
    Dev "call BattleManager SetAuto true"; Start-Sleep 14; Grab 'battle_log'; Start-Sleep 12
  }
  'dice' {
    Dev "lua GoOtherMap('息宁城')"; Start-Sleep 13; Dev "open gamble 5000"; Start-Sleep 3
    Go "click 530 380" "wait 900" "click 1050 245" "wait 900"; Grab 'dice'
  }
}
"done $part"
