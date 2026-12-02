param(
    [string]$IkemenRoot = (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Ikemen-GO'),
    [switch]$Prepare,
    [ValidateSet('Stage14', 'Stage15', 'Stage16', 'Stage17', 'Stage18', 'Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28', 'Stage29', 'Stage30', 'Stage31')]
    [string]$CaptureProfile = 'Stage14',
    [string]$RunDirectory = 'local-mugen/stage14-reference',
    [ValidateRange(1, 2147483646)]
    [int]$Seed = 1337,
    [ValidateRange(75, 600)]
    [int]$LastFrame = 75,
    [string[]]$Cases,
    [string]$PreparedEngineDirectory,
    [string]$PhysicalCasesPath,
    [switch]$Stage25GuardControls,
    [switch]$Stage25MotionControls
)

$ErrorActionPreference = 'Stop'
$traceProfile = if ($CaptureProfile -in @('Stage29', 'Stage30', 'Stage31')) { 'Stage28' } else { $CaptureProfile }
if ($LastFrame -ne 75 -and $traceProfile -notin @('Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) {
    throw 'Extended reference traces are only enabled for Stage19 through Stage31'
}
$commit = '5dac5caf9a02a9b81bf2264e88a1bbf68e21bba0'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$workspace = [IO.Path]::GetFullPath((Join-Path $root $RunDirectory))
$localMugen = [IO.Path]::GetFullPath((Join-Path $root 'local-mugen')) + [IO.Path]::DirectorySeparatorChar
if (!$workspace.StartsWith($localMugen, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Reference output must be contained in local-mugen'
}
$engine = Join-Path $workspace 'engine'
if ($PreparedEngineDirectory) {
    if ($Prepare) { throw 'Prepare and PreparedEngineDirectory are mutually exclusive' }
    $engine = [IO.Path]::GetFullPath((Join-Path $root $PreparedEngineDirectory))
    if (!$engine.StartsWith($localMugen, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'A reused research engine must be contained in local-mugen'
    }
}
$results = Join-Path $workspace 'results'
if ((Test-Path -LiteralPath (Join-Path $results 'run-metadata.json')) -or
    @(Get-ChildItem -LiteralPath $results -File -ErrorAction SilentlyContinue | Where-Object {
        $_.Extension -eq '.jsonl' -or $_.Name -match '-(stdout|stderr)\.txt$'
    }).Count -gt 0) {
    throw "Reference evidence already exists at $results. Choose a fresh -RunDirectory."
}
$captureDir = $PSScriptRoot
$distances = [ordered]@{ whiff = 240; hit = 60; guard = 60; mirror = 60; 'crouch-guard' = 60; 'crouch-guard-late' = 60; 'crouch-guard-held' = 60; 'boundary-78' = 78; 'boundary-79' = 79; 'boundary-80' = 80 }
if ($CaptureProfile -eq 'Stage15') {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $distances = [ordered]@{}
    foreach ($mode in @('default', 'mode2')) {
        foreach ($case in @('whiff', 'hit', 'guard', 'crouch-guard', 'crouch-guard-late', 'mirror', 'close-60', 'close-64', 'far-65', 'boundary-86', 'boundary-87', 'trade', 'interrupt')) {
            $distances["$mode-$case"] = switch ($case) {
                whiff { 240 }
                'close-60' { 60 }
                'close-64' { 64 }
                'far-65' { 65 }
                'boundary-86' { 86 }
                'boundary-87' { 87 }
                default { 72 }
            }
        }
        $fractionalCase = "$mode-far-64p5"
        if ($Cases -contains $fractionalCase) { $distances[$fractionalCase] = 64.5 }
    }
}
if ($CaptureProfile -eq 'Stage16') {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $distances = [ordered]@{}
    foreach ($mode in @('default', 'mode2')) {
        foreach ($normal in @('light', 'heavy')) {
            $casesForNormal = @('hit', 'guard', 'crouch-guard', 'crouch-late', 'mirror', 'whiff', 'trade')
            $casesForNormal += if ($normal -eq 'light') { @('boundary-46', 'far-46p5', 'far-47') } else { @('sample-60', 'boundary-64', 'far-64p5', 'far-65', 'second-only', 'second-guard') }
            foreach ($case in $casesForNormal) {
                $distances["$mode-$normal-$case"] = switch ($case) {
                    'boundary-46' { 46 }
                    'far-46p5' { 46.5 }
                    'far-47' { 47 }
                    'sample-60' { 60 }
                    'boundary-64' { 64 }
                    'far-64p5' { 64.5 }
                    'far-65' { 65 }
                    'second-only' { 64 }
                    'second-guard' { 64 }
                    'whiff' { if ($normal -eq 'light') { 36 } else { 54 } }
                    default { if ($normal -eq 'light') { 44 } else { 62 } }
                }
            }
        }
        foreach ($scenario in @('guard-release', 'crouch-release', 'crouch-to-stand')) {
            $releaseCase = "$mode-heavy-$scenario"
            if ($Cases -contains $releaseCase) { $distances[$releaseCase] = 62 }
        }
        foreach ($distance in @(44, 70)) {
            $simultaneousCase = "$mode-light-both-$distance"
            if ($Cases -contains $simultaneousCase) { $distances[$simultaneousCase] = $distance }
        }
    }
}
if ($CaptureProfile -eq 'Stage17') {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $fixtures = [ordered]@{
        'light-near' = 44; 'light-far' = 60; 'heavy-near' = 62; 'heavy-far' = 72
        'far-trade' = 72; 'near-trade' = 44; 'near-heavy-trade' = 62; 'interrupt' = 72; 'second-only' = 64
        'carry-live' = 80; 'carry-last' = 80; 'carry-expired' = 80
        'mirror-heavy-near' = 62; 'mirror-heavy-far' = 72; 'mirror-far-trade' = 72; 'mirror-second-only' = 64
    }
    $distances = [ordered]@{}
    foreach ($mode in @('default', 'mode2')) {
        foreach ($fixture in $fixtures.GetEnumerator()) {
            $distances["$mode-damage-$($fixture.Key)"] = $fixture.Value
        }
        $carryEdgeCase = "$mode-damage-carry-edge"
        if ($Cases -contains $carryEdgeCase) { $distances[$carryEdgeCase] = 80 }
        foreach ($guardFixture in @('heavy-guard', 'mirror-heavy-guard', 'heavy-far-guard', 'mirror-heavy-far-guard')) {
            $guardCase = "$mode-damage-$guardFixture"
            if ($Cases -contains $guardCase) { $distances[$guardCase] = 62 }
        }
    }
}
if ($CaptureProfile -eq 'Stage18') {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $distances = [ordered]@{}
    foreach ($mode in @('default', 'mode2')) {
        foreach ($second in @(8, 9, 10, 11, 12, 13, 15, 16, 17, 18)) {
            $distances["$mode-reentry-whiff-$second"] = 100
        }
        foreach ($second in @(9, 17, 18, 19, 20, 21, 22, 23, 24, 26, 27, 28, 29)) {
            $distances["$mode-reentry-far-hit-$second"] = 60
        }
        foreach ($fixture in @(
            @{Name = 'held'; Distance = 100},
            @{Name = 'whiff-held-10'; Distance = 100},
            @{Name = 'whiff-held-11'; Distance = 100},
            @{Name = 'whiff-both-12'; Distance = 100},
            @{Name = 'whiff-heavy-12'; Distance = 100},
            @{Name = 'mirror-whiff-12'; Distance = 100},
            @{Name = 'near-jump-20'; Distance = 36},
            @{Name = 'boundary-46-23'; Distance = 46},
            @{Name = 'boundary-46p5-23'; Distance = 46.5},
            @{Name = 'near-hit-23'; Distance = 44},
            @{Name = 'near-tight-hit-23'; Distance = 36},
            @{Name = 'near-guard-23'; Distance = 44},
            @{Name = 'near-crouch-23'; Distance = 44},
            @{Name = 'mirror-near-hit-23'; Distance = 44},
            @{Name = 'far-guard-23'; Distance = 60},
            @{Name = 'far-hit-held-17'; Distance = 60},
            @{Name = 'whiff-down-11'; Distance = 100},
            @{Name = 'whiff-down-12'; Distance = 100},
            @{Name = 'far-hit-down-19'; Distance = 60},
            @{Name = 'approach-90-20'; Distance = 90},
            @{Name = 'approach-92-20'; Distance = 92},
            @{Name = 'approach-94p5-20'; Distance = 94.5},
            @{Name = 'approach-95-20'; Distance = 95},
            @{Name = 'mirror-approach-90-20'; Distance = 90},
            @{Name = 'approach-96-20'; Distance = 96},
            @{Name = 'approach-100-20'; Distance = 100},
            @{Name = 'approach-104-20'; Distance = 104},
            @{Name = 'mirror-approach-100-20'; Distance = 100}
        )) {
            $distances["$mode-reentry-$($fixture.Name)"] = $fixture.Distance
        }
        foreach ($scenario in @('whiff-heavy16-light17', 'mirror-whiff-heavy16-light17')) {
            $priorityCase = "$mode-reentry-$scenario"
            if ($Cases -contains $priorityCase) { $distances[$priorityCase] = 100 }
        }
    }
}
if ($CaptureProfile -eq 'Stage19') {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $distances = [ordered]@{}
    foreach ($fixture in @(
        @{Name = 'whiff-9'; Distance = 100},
        @{Name = 'whiff-8'; Distance = 100},
        @{Name = 'whiff-10'; Distance = 100},
        @{Name = 'whiff-11'; Distance = 100},
        @{Name = 'whiff-12'; Distance = 100},
        @{Name = 'whiff-17'; Distance = 100},
        @{Name = 'hit-20'; Distance = 60},
        @{Name = 'guard-20'; Distance = 60},
        @{Name = 'hit-17'; Distance = 60},
        @{Name = 'hit-18'; Distance = 60},
        @{Name = 'hit-19'; Distance = 60},
        @{Name = 'hit-21'; Distance = 60},
        @{Name = 'hit-22'; Distance = 60},
        @{Name = 'hit-23'; Distance = 60},
        @{Name = 'hit-held-11'; Distance = 60},
        @{Name = 'hit-11'; Distance = 60},
        @{Name = 'hit-no-motion-20'; Distance = 60},
        @{Name = 'guard-22'; Distance = 60},
        @{Name = 'guard-23'; Distance = 60},
        @{Name = 'mirror-hit-20'; Distance = 60},
        @{Name = 'mirror-whiff-9'; Distance = 100},
        @{Name = 'near-whiff-17'; Distance = 36},
        @{Name = 'neutral-9'; Distance = 100}
    )) {
        $distances["default-special-$($fixture.Name)"] = $fixture.Distance
    }
    $distances['mode2-special-hit-20'] = 60
    $distances['mode2-special-whiff-9'] = 100
    foreach ($case in @(
        @{Name = 'far-whiff-9'; Distance = 142},
        @{Name = 'outside-whiff-9'; Distance = 180},
        @{Name = 'dual-9'; Distance = 100},
        @{Name = 'mirror-dual-9'; Distance = 100},
        @{Name = 'terminal-heavy16-17'; Distance = 100}
    )) {
        $supplement = "default-special-$($case.Name)"
        if ($Cases -contains $supplement) { $distances[$supplement] = $case.Distance }
    }
}
if ($CaptureProfile -eq 'Stage20') {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $distances = [ordered]@{}
    foreach ($fixture in @(
        @{Name = 'whiff-16'; Distance = 36}, @{Name = 'whiff-17'; Distance = 36},
        @{Name = 'whiff-18'; Distance = 36}, @{Name = 'whiff-19'; Distance = 36},
        @{Name = 'whiff-20'; Distance = 36}, @{Name = 'whiff-25'; Distance = 36},
        @{Name = 'hit-11'; Distance = 36}, @{Name = 'hit-held-11'; Distance = 36},
        @{Name = 'hit-17'; Distance = 36}, @{Name = 'hit-18'; Distance = 36},
        @{Name = 'hit-19'; Distance = 36}, @{Name = 'hit-20'; Distance = 36},
        @{Name = 'hit-21'; Distance = 36}, @{Name = 'hit-22'; Distance = 36},
        @{Name = 'hit-23'; Distance = 36}, @{Name = 'hit-no-motion-20'; Distance = 36},
        @{Name = 'guard-20'; Distance = 36}, @{Name = 'guard-22'; Distance = 36},
        @{Name = 'guard-23'; Distance = 36}, @{Name = 'crouch-guard-20'; Distance = 36},
        @{Name = 'mirror-hit-20'; Distance = 36}, @{Name = 'mirror-guard-20'; Distance = 36},
        @{Name = 'mirror-whiff-17'; Distance = 36}, @{Name = 'hit-far-23'; Distance = 44},
        @{Name = 'guard-far-23'; Distance = 44}, @{Name = 'boundary-46-20'; Distance = 46},
        @{Name = 'boundary-46p5-20'; Distance = 46.5},
        @{Name = 'dual-20'; Distance = 36}, @{Name = 'mirror-dual-20'; Distance = 36}
    )) {
        $distances["default-near-wave-$($fixture.Name)"] = $fixture.Distance
    }
    $distances['mode2-near-wave-hit-20'] = 36
    $distances['mode2-near-wave-reentry-23'] = 36
    foreach ($scenario in @('mixed-sequential', 'mirror-mixed-sequential', 'whiff-terminal-heavy-light-25', 'whiff-terminal-heavy-wave-25')) {
        $supplement = "default-near-wave-$scenario"
        if ($Cases -contains $supplement) { $distances[$supplement] = 36 }
    }
}
if ($CaptureProfile -eq 'Stage21') {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $distances = [ordered]@{}
    $fixtures = [ordered]@{
        '62' = @('hit-held-11', 'hit-20', 'hit-22', 'hit-25', 'hit-34', 'hit-39', 'hit-40', 'hit-none-0',
            'guard-20', 'guard-25', 'guard-34', 'guard-none-0', 'crouch-guard-20', 'mirror-hit-34', 'mirror-guard-20')
        '64' = @('second-only-11', 'second-only-14', 'second-only-23', 'second-only-28', 'second-only-29', 'second-only-none-0',
            'second-guard-14', 'second-guard-23', 'second-guard-none-0', 'mirror-second-only-23')
        '54' = @('whiff-16', 'whiff-17', 'whiff-25', 'whiff-26', 'whiff-light-26', 'whiff-41', 'mirror-whiff-17')
    }
    foreach ($distance in $fixtures.Keys) {
        foreach ($scenario in $fixtures[$distance]) {
            $distances["default-heavy-wave-$scenario"] = [int]$distance
        }
    }
    $distances['mode2-heavy-wave-hit-20'] = 62
    $distances['mode2-heavy-wave-hit-none-0'] = 62
    foreach ($scenario in @('mixed-sequential', 'mirror-mixed-sequential')) {
        $supplement = "default-heavy-wave-$scenario"
        if ($Cases -contains $supplement) { $distances[$supplement] = 62 }
    }
    foreach ($scenario in @('guard-release-20', 'guard-release-34')) {
        $supplement = "default-heavy-wave-$scenario"
        if ($Cases -contains $supplement) { $distances[$supplement] = 62 }
    }
}
if ($CaptureProfile -eq 'Stage22') {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $distances = [ordered]@{}
    foreach ($scenario in @('hit-0','held-down-0','guard-0','crouch-guard-0','interrupt-0','mirror-hit-0',
        'hit-20','hit-held-11','hit-21','hit-29','guard-20','crouch-guard-20','mirror-hit-20',
        'neutral-motion-5','stand-0','stand-chain-23','crouch-chain-22','crouch-chain-23','mixed-20')) {
        $distances["default-crouch-wave-$scenario"] = 54
    }
    $distances['default-crouch-wave-interrupt-0'] = 44
    foreach ($scenario in @('whiff-0','whiff-8','whiff-9','whiff-10','whiff-18')) {
        $distances["default-crouch-wave-$scenario"] = 140
    }
    $distances['mode2-crouch-wave-hit-20'] = 54
    $distances['mode2-crouch-wave-hit-0'] = 54
    foreach ($scenario in @('incoming-wave-20','incoming-wave-25')) {
        $supplement = "default-crouch-wave-$scenario"
        if ($Cases -contains $supplement) { $distances[$supplement] = 140 }
    }
    if ($Cases -contains 'default-crouch-wave-near-hit-21') {
        $distances['default-crouch-wave-near-hit-21'] = 36
    }
}
if ($CaptureProfile -eq 'Stage23') {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $distances = [ordered]@{}
    foreach ($scenario in @('hit-0','held-down-0','guard-0','crouch-guard-0','crouch-hit-0',
        'mirror-hit-0','stand-0','dual-button-0','hit-22','hit-28','hit-29','hit-43',
        'hit-held-14','hit-14','guard-22','crouch-guard-22','crouch-hit-22','mirror-hit-22','mixed-22')) {
        $distances["default-crouch-heavy-wave-$scenario"] = 54
    }
    $distances['default-crouch-heavy-wave-interrupt-0'] = 44
    foreach ($scenario in @('whiff-0','whiff-9','whiff-10','whiff-11','whiff-17','whiff-18',
        'whiff-32','compete-11','incoming-wave-22','incoming-wave-28')) {
        $distances["default-crouch-heavy-wave-$scenario"] = 140
    }
    $distances['default-crouch-heavy-wave-approach-11'] = 95
    $distances['default-crouch-heavy-wave-approach-0'] = 95
    $distances['mode2-crouch-heavy-wave-hit-22'] = 54
    $distances['mode2-crouch-heavy-wave-hit-0'] = 54
    foreach ($scenario in @('down-forward-heavy-0','down-forward-both-0','down-back-heavy-0','crouch-hit-release-0',
        'guard-release-22','crouch-guard-release-22')) {
        $supplement = "default-crouch-heavy-wave-$scenario"
        if ($Cases -contains $supplement) { $distances[$supplement] = 54 }
    }
    foreach ($scenario in @('whiff-7','whiff-8','rising-upper-11','rising-upper-18','incoming-wave-20')) {
        $supplement = "default-crouch-heavy-wave-$scenario"
        if ($Cases -contains $supplement) { $distances[$supplement] = 140 }
    }
}
if ($CaptureProfile -eq 'Stage24') {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $distances = [ordered]@{}
    foreach ($scenario in @('hit-0','crouch-hit-0','guard-0','crouch-guard-0','mirror-hit-0','held-down-0','stand-0',
        'air-0','stand-to-down-0','jump-and-kick-0','light-kick-0','down-light-kicks-0','down-light-and-kick-0','down-heavy-and-kick-0',
        'down-forward-heavy-and-kick-0','down-forward-kick-0','down-back-kick-0','hit-27','hit-33',
        'hit-34','hit-held-19','hit-19','crouch-guard-27','guard-27','crouch-hit-27','mirror-hit-27','mixed-27')) {
        $distances["default-crouch-kick-wave-$scenario"] = 54
    }
    $distances['default-crouch-kick-wave-interrupt-0'] = 44
    foreach ($scenario in @('whiff-0','whiff-12','whiff-13','whiff-14','whiff-15','whiff-16','whiff-17','whiff-22',
        'whiff-23','whiff-45','repeat-kick-23','repeat-kick-45','compete-kick-16','compete-heavy-16',
        'incoming-wave-16','incoming-wave-26','incoming-wave-34','incoming-wave-35')) {
        $distances["default-crouch-kick-wave-$scenario"] = 150
    }
    $distances['default-crouch-kick-wave-approach-16'] = 110
    $distances['default-crouch-kick-wave-approach-0'] = 110
    $distances['default-crouch-kick-wave-edge-16'] = 116
    $distances['default-crouch-kick-wave-edge-0'] = 116
    $distances['default-crouch-kick-wave-incoming-wave-22'] = 180
    $distances['default-crouch-kick-wave-hit-repeat-kick-56'] = 54
    $distances['default-crouch-kick-wave-hit-repeat-kick-walk-58'] = 54
    $distances['default-crouch-kick-wave-tech-split-56'] = 54
    $distances['default-crouch-kick-wave-repeat-kick-light-45'] = 150
    $distances['mode2-crouch-kick-wave-hit-27'] = 54
    $distances['mode2-crouch-kick-wave-hit-0'] = 54
    foreach ($number in 30..72) {
        foreach ($inputKind in @('tech', 'tech-held')) {
            $tech = "default-crouch-kick-wave-$inputKind-$number"
            if ($Cases -contains $tech) { $distances[$tech] = 54 }
        }
    }
}
if (($Stage25GuardControls -or $Stage25MotionControls) -and $CaptureProfile -ne 'Stage25') {
    throw 'Stage 25 supplemental cases require -CaptureProfile Stage25'
}
if ($Stage25GuardControls -and $Stage25MotionControls) {
    throw 'Choose one Stage 25 supplemental case batch per run'
}
$physicalCases = $null
if ($traceProfile -in @('Stage25', 'Stage26', 'Stage27', 'Stage28')) {
    $captureDir = Join-Path $root 'tools/Stage15Reference'
    $caseFile = if ($Stage25GuardControls) { 'GuardControls.json' }
        elseif ($Stage25MotionControls) { 'MotionControls.json' } else { 'Cases.json' }
    $physicalCases = [ordered]@{}
    $physicalCaseFile = if ($PhysicalCasesPath) { Join-Path $root $PhysicalCasesPath } else { Join-Path $root "tools/${CaptureProfile}Reference/$caseFile" }
    foreach ($property in (Get-Content -LiteralPath $physicalCaseFile -Raw |
            ConvertFrom-Json).PSObject.Properties) {
        $physicalCases[$property.Name] = $property.Value
    }
    $distances = [ordered]@{}
    foreach ($case in $physicalCases.GetEnumerator()) { $distances[$case.Key] = $case.Value.distance }
}
if (!$Cases) { $Cases = @($distances.Keys) }
foreach ($caseName in $Cases) {
    if (!$distances.Contains($caseName)) { throw "Unknown $CaptureProfile case $caseName" }
}
$runtime = Join-Path $IkemenRoot 'test-runtime/round2-5dac5caf'
$tools = Join-Path $IkemenRoot 'test-runtime/tools'
$archive = Join-Path $root 'local-mugen/terry.zip'
$terryHash = '299203338248952735fd33b4951aba84b39580123290abd8ac70387580ff4698'
$expectedSourceHashes = @{
    'Terry-N.cns' = 'dcbee6b2378faf00c7b7912a393e3c640ff3b9179b113b14b7c2ce9a5ecbab75'
    'Terry.cmd' = 'ee57ffe1d6d4a2770b47590ab69177de79b24ccfc0153702dd3602f633507b59'
    'Terry.air' = '252646cc2940f776e94df0b7b7fd3772e098d75fda6e9b781135eaa36e0fd851'
}
if ($traceProfile -in @('Stage17', 'Stage18', 'Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) {
    $expectedSourceHashes['Terry-2-3.cns'] = '90b83cdacd33a3800a825ee42bdbd6502b7989f4dec358126587edeb4495fdc4'
}
if ($traceProfile -in @('Stage18', 'Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) {
    $expectedSourceHashes['Helper.cns'] = 'b2d683f70a3c6dd76587edee1a54f0638f9c6e006d5c70af598ff9b0163dd62a'
}
if ($traceProfile -in @('Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) {
    $expectedSourceHashes['Terry-S.cns'] = '60171bf640c7e8316d34e2b0ab001f663472bfd14dc66d174dcf5a8eebd8dc21'
}
if ($traceProfile -in @('Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) {
    $expectedSourceHashes['Constants.cns'] = 'f2dec82cca8857f78a702ee03149642c632a2efa2a70f01ac2129ca82fa98c55'
}
if ($traceProfile -in @('Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) {
    $expectedSourceHashes['common_kof.cns'] = '3b934b5390e0b805df549db35601b4882d6c28b9165b56e3dcff72d3bd86c65b'
}
if ($CaptureProfile -in @('Stage29', 'Stage30', 'Stage31')) {
    $expectedSourceHashes['Terry.cns'] = 'd1c25e17949ce0322742dd41cc4aa5a5490bf123a85803dfb5c2576460eb7fc1'
}
if ($CaptureProfile -in @('Stage30', 'Stage31')) {
    $expectedSourceHashes['Terry-KOF98.def'] = 'eb6507b8e5fed6e4f71107a539616c7c6f0d4a568e67f7b9c8fc5cd7445471d7'
}

if ((Get-FileHash -LiteralPath $archive).Hash -ne $terryHash) {
    throw 'Terry archive hash differs from the Stage 14 reference'
}
if ($Prepare) {
    if (Test-Path -LiteralPath $engine) {
        throw "The isolated engine already exists at $engine. Run without -Prepare to reuse it."
    }
    New-Item -ItemType Directory -Force -Path $engine | Out-Null
    $sourceZip = Join-Path $workspace 'ikemen-source.zip'
    & git -C $IkemenRoot archive --format=zip --output=$sourceZip $commit
    if ($LASTEXITCODE -ne 0) { throw "Could not archive IKEMEN GO $commit" }
    Expand-Archive -LiteralPath $sourceZip -DestinationPath $engine
    foreach ($directory in @('data', 'external', 'font', 'stages', 'chars/kfm', 'sound')) {
        & robocopy (Join-Path $runtime $directory) (Join-Path $engine $directory) /E /XC /XN /XO /NFL /NDL /NJH /NJS /NP
        if ($LASTEXITCODE -ge 8) { throw "Could not copy reference runtime directory $directory" }
    }
    $save = Join-Path $engine 'save'
    New-Item -ItemType Directory -Force -Path $save | Out-Null
    Copy-Item -LiteralPath (Join-Path $runtime 'save/config.ini') -Destination $save

    $terry = Join-Path $engine 'chars/terry'
    Expand-Archive -LiteralPath $archive -DestinationPath $terry
    if (!(Test-Path -LiteralPath (Join-Path $terry 'Terry-KOF98.def'))) {
        $def = @(Get-ChildItem -LiteralPath $terry -Recurse -File -Filter 'Terry-KOF98.def')
        if ($def.Count -ne 1) { throw 'Terry archive has no unique Terry-KOF98.def' }
        Copy-Item -Path (Join-Path $def[0].DirectoryName '*') -Destination $terry -Recurse
    }

    # A separate Git directory makes git apply resolve paths against the isolated engine.
    & git -C $engine init --quiet
    if ($LASTEXITCODE -ne 0) { throw 'Could not initialize the isolated source directory' }
    & git -C $engine apply (Join-Path $IkemenRoot 'docs/combat-research/runtime-round2/instrumentation.patch')
    if ($LASTEXITCODE -ne 0) { throw 'Could not apply the pinned research hooks' }
    Copy-Item -LiteralPath (Join-Path $captureDir 'combat_research.go.txt') -Destination (Join-Path $engine 'src/combat_research.go')
    $bytecode = Join-Path $engine 'src/bytecode.go'
    $source = [IO.File]::ReadAllText($bytecode)
    $newline = if ($source.Contains([string][char]13 + [char]10)) { [string][char]13 + [char]10 } else { [string][char]10 }
    $before = 'crun.hitdef.finalizeParams(crun, nil)' + $newline
    $index = $source.IndexOf($before, [StringComparison]::Ordinal)
    if ($index -lt 0) { throw 'Cannot find HitDef finalization in pinned source' }
    $source = $source.Insert($index + $before.Length, [string][char]9 + 'researchHitDef(crun)' + $newline)
    [IO.File]::WriteAllText($bytecode, $source)
    if ($CaptureProfile -in @('Stage17', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage29', 'Stage30', 'Stage31')) {
        & (Join-Path $root 'tools/Stage17Reference/Install-TraceHooks.ps1') -Engine $engine
    }
    if ($CaptureProfile -in @('Stage18', 'Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage29', 'Stage30', 'Stage31')) {
        & (Join-Path $root 'tools/Stage18Reference/Install-TraceHooks.ps1') -Engine $engine
    }
    if ($CaptureProfile -eq 'Stage29') {
        & (Join-Path $root 'tools/Stage29Reference/Install-TraceHooks.ps1') -Engine $engine
    }
    if ($CaptureProfile -eq 'Stage30') {
        & (Join-Path $root 'tools/Stage30Reference/Install-TraceHooks.ps1') -Engine $engine
    }
    if ($CaptureProfile -eq 'Stage31') {
        & (Join-Path $root 'tools/Stage31Reference/Install-TraceHooks.ps1') -Engine $engine
    }
    $env:MSYSTEM = 'MINGW64'
    $env:GOFLAGS = '-buildvcs=false'
    $env:STAGE14_IKEMEN_ENGINE = $engine
    $env:STAGE14_IKEMEN_GO_BIN = Join-Path $tools 'go/bin'
    & (Join-Path $tools 'msys64/usr/bin/bash.exe') -lc 'export PATH="$(cygpath "$STAGE14_IKEMEN_GO_BIN"):$PATH"; cd "$(cygpath "$STAGE14_IKEMEN_ENGINE")"; BUILD_FFMPEG=no DEBUG_BUILD=1 bash build/build.sh Win64'
    if ($LASTEXITCODE -ne 0) { throw 'Could not build the isolated IKEMEN GO runtime' }
}

$terry = Join-Path $engine 'chars/terry'
foreach ($filename in $expectedSourceHashes.Keys) {
    if ((Get-FileHash -LiteralPath (Join-Path $terry $filename)).Hash -ne $expectedSourceHashes[$filename]) {
        throw "Reference source hash mismatch for $filename"
    }
}
$exe = Join-Path $engine 'Ikemen_GO.exe'
New-Item -ItemType Directory -Force -Path $results | Out-Null
$env:PATH = (Join-Path $tools 'msys64/mingw64/bin') + ';' + $env:PATH
$arguments = '-p1 terry/Terry-KOF98.def -p2 terry/Terry-KOF98.def -s stages/kfm.def -time 99 -rounds 1 -windowed -nojoy -nosound'
$enc = [Text.UTF8Encoding]::new($false)
$metadata = [ordered]@{
    engine = 'IKEMEN GO'
    commit = $commit
    executable_sha256 = (Get-FileHash -LiteralPath $exe).Hash.ToLowerInvariant()
    terry_archive_sha256 = $terryHash
    source_sha256 = $expectedSourceHashes
    config_sha256 = (Get-FileHash -LiteralPath (Join-Path $engine 'save/config.ini')).Hash.ToLowerInvariant()
    arguments = $arguments
    scenario_distance = $distances
}
if ($CaptureProfile -ne 'Stage14') { $metadata.capture_profile = $CaptureProfile }
if ($traceProfile -in @('Stage17', 'Stage18', 'Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) {
    $metadata.rng_seed = $Seed
    $metadata.executed_cases = @($Cases)
}
if ($LastFrame -ne 75) {
    $metadata.last_frame = $LastFrame
}
[IO.File]::WriteAllText((Join-Path $results 'run-metadata.json'), ($metadata | ConvertTo-Json -Depth 6) + [char]10, $enc)
foreach ($caseName in $Cases) {
    $env:RESEARCH_CASE = $caseName
    $env:RESEARCH_DISTANCE = $distances[$caseName].ToString([Globalization.CultureInfo]::InvariantCulture)
    if ($traceProfile -in @('Stage17', 'Stage18', 'Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) {
        $env:RESEARCH_SEED = $Seed.ToString([Globalization.CultureInfo]::InvariantCulture)
    }
    if ($traceProfile -in @('Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) {
        $env:RESEARCH_LAST_FRAME = $LastFrame.ToString([Globalization.CultureInfo]::InvariantCulture)
    }
    if ($physicalCases) {
        $env:RESEARCH_PHYSICAL_INPUTS = $physicalCases[$caseName] | ConvertTo-Json -Depth 6 -Compress
    }
    $env:RESEARCH_TRACE = Join-Path $results "$caseName.jsonl"
    $stderr = Join-Path $results "$caseName-stderr.txt"
    $caseArguments = $arguments
    if ($CaptureProfile -ne 'Stage14') {
        $env:RESEARCH_MODE_TRACE = Join-Path $results "$caseName-mode.jsonl"
        $p1Palette = if ($caseName.StartsWith('mode2-')) { 7 } else { 1 }
        $caseArguments += " -p1.pal $p1Palette -p2.pal 2"
    }
    $process = Start-Process -FilePath $exe -WorkingDirectory $engine -ArgumentList $caseArguments -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput (Join-Path $results "$caseName-stdout.txt") -RedirectStandardError $stderr
    $timeout = if ($traceProfile -in @('Stage18', 'Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) { 90000 } else { 45000 }
    if (!$process.WaitForExit($timeout)) {
        Stop-Process -Id $process.Id
        throw "Reference case $caseName timed out. Inspect $stderr"
    }
    $process.Refresh()
    # Windows PowerShell 5.1 does not populate Start-Process -PassThru ExitCode for redirected
    # processes; the DONE marker on stderr is the engine's os.Exit(0) proof, so an unreadable
    # exit code alone must not fail a completed case.
    $exitCode = $null
    try { $exitCode = $process.ExitCode } catch { $exitCode = $null }
    if ((Get-Content -LiteralPath $stderr -Raw) -notmatch "COMBAT_RESEARCH_DONE $caseName" -or
        ($null -ne $exitCode -and $exitCode -ne 0)) {
        throw "Reference case $caseName did not complete. Inspect $stderr"
    }
    $trace = Get-FileHash -LiteralPath $env:RESEARCH_TRACE
    $caseMetadata = [ordered]@{
        case = $caseName
        executable_sha256 = $metadata.executable_sha256
        config_sha256 = $metadata.config_sha256
        initial_distance = $distances[$caseName]
        trace_sha256 = $trace.Hash.ToLowerInvariant()
    }
    if ($CaptureProfile -ne 'Stage14') { $caseMetadata.arguments = $caseArguments }
    if ($traceProfile -in @('Stage17', 'Stage18', 'Stage19', 'Stage20', 'Stage21', 'Stage22', 'Stage23', 'Stage24', 'Stage25', 'Stage26', 'Stage27', 'Stage28')) { $caseMetadata.rng_seed = $Seed }
    if ($physicalCases) { $caseMetadata.physical_inputs = $physicalCases[$caseName] }
    [IO.File]::WriteAllText((Join-Path $results "$caseName-metadata.json"), ($caseMetadata | ConvertTo-Json -Depth 6) + [char]10, $enc)
    $trace
}
