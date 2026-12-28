param(
  [string]$Game=$(if($env:RIMWORLD_DIR){$env:RIMWORLD_DIR}else{[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))}),
  [string]$Harmony=$(if($env:HARMONY_PATH){$env:HARMONY_PATH}else{Join-Path (Split-Path (Split-Path $Game)) 'workshop\content\294100\2009463077\1.7\Assemblies\0Harmony.dll'}),
  [switch]$Test,
  [string]$Cecil=(Join-Path (Split-Path (Split-Path $Game)) 'workshop\content\294100\839005762\1.2\Assemblies\Mono.Cecil.dll')
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$lib=Join-Path $root '1.7\Assemblies\RimAccessories.dll'
$core=Join-Path $Game 'Assembly-CSharp.dll'
$runtime=[Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()

Add-Type -AssemblyName Microsoft.CodeAnalysis
Add-Type -AssemblyName Microsoft.CodeAnalysis.CSharp
$refs=@($core,$Harmony,"$Game\UnityStubs.dll","$Game\Waylith.dll")
foreach($f in $refs){if(!(Test-Path -LiteralPath $f)){throw "Missing reference: $f"}}
function Build-RimLibrary($name,$files,$target,[switch]$Exe) {
  $paths=@((Get-ChildItem -LiteralPath $Game -File -Filter '*.dll').FullName | Where-Object { [IO.Path]::GetFileName($_) -match '^(System[.](?!IO.Compression.Native).+|System|Microsoft.CSharp|netstandard|mscorlib)\.dll$' }) + $refs
  if($Exe){ $paths+=$lib }
  $meta=[Microsoft.CodeAnalysis.MetadataReference[]]@(foreach($file in ($paths | Sort-Object -Unique)){
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($file)
  })
  $src=[Microsoft.CodeAnalysis.SyntaxTree[]]@(foreach($f in ($files|Sort-Object Name)){
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($f.FullName),$null,$f.Name)
  })
  $kind=if($Exe){[Microsoft.CodeAnalysis.OutputKind]::ConsoleApplication}else{[Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary}
  $options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new($kind).WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release)
  $compiler=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($name,$src,$meta,$options)
  $stream=[IO.MemoryStream]::new()
  try {
    $r=$compiler.Emit($stream)
    $r.Diagnostics | Where-Object Severity -in 'Error','Warning'|ForEach-Object ToString
    if(!$r.Success){ throw "Build failed: $name" }
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
    [IO.File]::WriteAllBytes($target,$stream.ToArray())
    "$name built ($($stream.Length) bytes)"
  }finally{$stream.Dispose()}
}
Build-RimLibrary RimAccessories (Get-ChildItem $PSScriptRoot -Filter '*.cs') $lib
if($Test){ & "$root\Tests\Run.ps1" }


