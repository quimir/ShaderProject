# 只在独立的临时仓库模拟收尾，不使用当前仓库的钩子、远程或学习记录。
$ErrorActionPreference='Stop'
$base=[IO.Path]::GetTempPath()
$root=Join-Path $base ('shader-course-'+[guid]::NewGuid().ToString('N'))
$dir=Join-Path $root LEARNING
function Assert-LearningCheck($ok,$message){ if(!$ok){throw $message} }
function Get-TestCard([string]$id,[switch]$start,[string]$result){
    $extra=@{}
    if($result){$extra=@{Result=$result;Evidence='测试值 (0,1,0)'}}
    & "$dir/segment.ps1" -Id $id -Start:$start -ProjectPath $root @extra
}
try{
    [void][IO.Directory]::CreateDirectory($dir)
    foreach($file in 'PROGRESS.md','task-knowledge.json','task-supplements.json','resources-index.json','after-class.ps1','segment.ps1','daily-brief.ps1','sync.ps1'){
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $dir
    }
    $index=Join-Path $dir task-knowledge.json
    $db=Get-Content $index -Raw -Encoding utf8|ConvertFrom-Json
    $supp=(Get-Content "$dir/task-supplements.json" -Raw -Encoding utf8|ConvertFrom-Json).supplements
    $ids=@($db.tasks.PSObject.Properties.Name)
    Assert-LearningCheck ($ids.Count -eq 28) '里程碑缺失'
    $done=@{}
    $count=0
    foreach($id in $ids){
        $t=$db.tasks.$id
        Assert-LearningCheck ($t.segments.Count -ge 2 -and $supp.$id) "$id 没有拆分或缺补充材料"
        foreach($req in $t.requires){ Assert-LearningCheck ($req -in $ids) "$id 的依赖不存在" }
        foreach($s in $t.segments){
            $count++
            Assert-LearningCheck ($s.id.StartsWith("$id-") -and !$done[$s.id] -and $s.title -and $s.setup -and $s.watch -and $s.accept) "$id 小段不完整"
            $done[$s.id]=$true
        }
    }
    $resources=(Get-Content "$dir/resources-index.json" -Raw -Encoding utf8|ConvertFrom-Json).afterClass
    foreach($key in $resources.PSObject.Properties.Name){
        Assert-LearningCheck ($done[$key] -and $resources.$key.Count -in 1,2) "选读条目不匹配 $key"
        foreach($item in $resources.$key){
            Assert-LearningCheck ($item.title -and $item.focus -and $item.format -and $item.url -match '^https://') "资料不完整 $key"
        }
    }
    Assert-LearningCheck (!(& "$dir/after-class.ps1")) '无记录时不应显示课后资料'
    $card='T0.3-04'
    $null=Get-TestCard $card -Start
    $db.tasks.'T0.3'.segments[3].accept='新判据'
    $db.version++
    $db|ConvertTo-Json -Depth 12|Set-Content $index -Encoding utf8
    Assert-LearningCheck (-not ((Get-TestCard $card) -match '新判据')) '旧题被覆盖'
    $end=Get-TestCard $card -Result '继续'
    Assert-LearningCheck ($end -match 'Cross products' -and $end -match '不计验收') '继续学习时漏掉可选资料'
    Assert-LearningCheck ((Get-TestCard $card) -match '测试值') '未恢复作答'
    $null=Get-TestCard $card -Result '作废'
    Assert-LearningCheck (!(& "$dir/after-class.ps1")) '作废后仍显示资料'
    Assert-LearningCheck ((Get-TestCard $card -Start) -match '新判据') '未启用新版本'
    foreach($s in $db.tasks.'T1.6'.segments){
        $null=Get-TestCard $s.id -Start
        $null=Get-TestCard $s.id -Result '通过'
    }
    git -C $root init --quiet
    if($LASTEXITCODE -ne 0 -or !(Test-Path "$root/.git")){throw '临时仓库初始化失败'}
    git -C $root config user.email test@example.invalid
    git -C $root config user.name CourseTest
    git -C $root config core.hooksPath "$root/no-hooks"
    git -C $root config commit.gpgSign false
    & "$dir/sync.ps1" -ProjectPath $root -Task T1.6 -Message '临时验证' -NextTask T0.3 -NextSegment T0.3-04 -NextEntry '主线恢复' -NextState 进行中 -NoPush
    if($LASTEXITCODE -ne 0){throw '测试收尾失败'}
    $progress=Get-Content "$dir/PROGRESS.md" -Raw -Encoding utf8
    $brief=Get-Content "$root/.daily/TODAY.md" -Raw -Encoding utf8
    Assert-LearningCheck ($progress.Contains('- [x] **T1.6**') -and $progress.Contains('当前小段: T0.3-04')) '支线覆盖主线或漏记'
    Assert-LearningCheck ($brief.Contains('新判据') -and $brief.Contains('主线恢复') -and !$brief.Contains('剩余预估')) '简报内容错误'
    Assert-LearningCheck ($brief.Contains('T0.3-04') -and $brief.Contains('已冻结')) '简报未沿用冻结状态'
    $null=Get-TestCard 'T0.3-01' -Start
    $end=Get-TestCard 'T0.3-01' -Result '通过'
    Assert-LearningCheck ($end -match 'writing-shaders-urp-unlit-normals' -and $end -match 'Shading 2') '未显示本段资料'
    Assert-LearningCheck (-not ((Get-TestCard 'T0.3-01') -match '课后选读')) '课后资源混入冻结卡'
    # 同一秒写入的支线记录不应影响此处测试，固定可比较的历史时间。
    foreach($file in Get-ChildItem "$dir/sessions/T1.6-*.json"){
        $old=Get-Content $file.FullName -Raw -Encoding utf8|ConvertFrom-Json
        $old.attempts[-1].date='2020-01-01 00:00:00 +08:00'
        $old|ConvertTo-Json -Depth 15|Set-Content $file.FullName -Encoding utf8
    }
    & "$dir/daily-brief.ps1" -Force -Quiet -ProjectPath $root
    $brief=Get-Content "$root/.daily/TODAY.md" -Raw -Encoding utf8
    Assert-LearningCheck ($brief.Contains('T0.3-01 · 课后选读') -and !$brief.Contains('Cross products')) '简报混淆当前段和上段'
    Write-Host "通过 · 28 个里程碑，$count 个小段，冻结、读档、作废、提版、支线、简报和本地同步"
}finally{
    $actual=[IO.Path]::GetFullPath($root)
    if((Split-Path -Parent $actual).TrimEnd('\','/') -eq $base.TrimEnd('\','/') -and
       (Split-Path -Leaf $actual) -match '^shader-course-[a-f0-9]{32}$' -and (Test-Path -LiteralPath $actual)){
        Remove-Item -LiteralPath $actual -Recurse -Force
    }
}
