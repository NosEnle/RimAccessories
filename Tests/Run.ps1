# Invoked by Source/Build.ps1 -Test. The game installation remains read-only.
$bin=Join-Path ([IO.Path]::GetTempPath()) ("RimAccessoriesTests-"+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($bin)
Build-RimLibrary RimAccessoriesTests (Get-ChildItem $PSScriptRoot -Filter '*.cs') "$bin\RimAccessoriesTests.dll" -Exe
foreach($file in @($lib,$Harmony,"$Game\UnityStubs.dll","$Game\Waylith.dll")){Copy-Item -LiteralPath $file -Destination $bin}
Add-Type -Path $Cecil
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory($Game)
$resolver.AddSearchDirectory($runtime)
$rp=[Mono.Cecil.ReaderParameters]::new()
$rp.AssemblyResolver=$resolver
$asm=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($core,$rp)
try {
  foreach($type in 'Verse.ModsConfig','Verse.UnityData'){
    $ctor=$asm.MainModule.GetType($type).Methods | Where-Object Name -eq '.cctor'
    $ctor.Body=[Mono.Cecil.Cil.MethodBody]::new($ctor)
    $ctor.Body.GetILProcessor().Emit([Mono.Cecil.Cil.OpCodes]::Ret)
  }
  # Keep the stat getter patchable from the actual ThingFilter.Allows method.
  $maxHP=$asm.MainModule.GetType('Verse.Thing').Methods | Where-Object Name -eq 'get_MaxHitPoints'
  $maxHP.NoInlining=$true
  $asm.Write("$bin\Assembly-CSharp.dll")
} finally {$asm.Dispose();$resolver.Dispose()}
'{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"},"configProperties":{"System.Runtime.TieredCompilation":false}}}' |Set-Content -LiteralPath "$bin\RimAccessoriesTests.runtimeconfig.json" -Encoding ascii
$alien=Join-Path (Split-Path (Split-Path $Game)) 'workshop\content\294100\839005762\1.7\Assemblies\AlienRace.dll'
$storage=Join-Path (Split-Path (Split-Path $Game)) 'workshop\content\294100\3825011982\1.7\Assemblies\MagicStorage.dll'
dotnet "$bin\RimAccessoriesTests.dll" $Game $root $alien $storage
if ($LASTEXITCODE -ne 0){throw 'Headless checks failed.'}
