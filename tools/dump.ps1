param([Parameter(Mandatory=$true)][string]$TypeList, [switch]$Methods)
$Types = $TypeList -split '\|'
$d = "D:\steam\steamapps\common\SimplePlanes\SimplePlanes_Data\Managed"
$script:resolved = New-Object 'System.Collections.Generic.HashSet[string]'
$handler = [ResolveEventHandler]{
  param($sender,$e)
  $n = ($e.Name).Split(',')[0]
  if(-not $script:resolved.Add($n)){ return $null }
  $p = Join-Path "D:\steam\steamapps\common\SimplePlanes\SimplePlanes_Data\Managed" "$n.dll"
  if(Test-Path $p){ return [System.Reflection.Assembly]::LoadFrom($p) }
  return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($handler)
$asm = [System.Reflection.Assembly]::LoadFrom((Join-Path $d "Assembly-CSharp.dll"))
$flags = [System.Reflection.BindingFlags]'Public,NonPublic,Instance,Static,DeclaredOnly'
foreach($name in $Types){
  $t = $asm.GetType($name)
  if(-not $t){ Write-Host "=== $name : NOT FOUND"; continue }
  Write-Host "=== $($t.FullName) : $($t.BaseType.Name)"
  if($t.IsEnum){ Write-Host ("  ENUM: " + (( [Enum]::GetNames($t)) -join ', ')); continue }
  $t.GetFields($flags) | Where-Object { $_.Name -notmatch 'Helper|b__' } | ForEach-Object { "  F $($_.FieldType.Name) $($_.Name)" }
  $t.GetProperties($flags) | Where-Object { $_.Name -notmatch 'Jundroo' } | ForEach-Object { "  P $($_.PropertyType.Name) $($_.Name)" }
  if($Methods){ $t.GetMethods($flags) | Where-Object { -not $_.IsSpecialName -and $_.Name -notmatch '^(get_|set_|<)' } | ForEach-Object { "  M $($_.ReturnType.Name) $($_.Name)(" + (($_.GetParameters() | ForEach-Object { "$($_.ParameterType.Name) $($_.Name)" }) -join ', ') + ")" } }
}
