"""Disassembles specific SimplePlanes methods and resolves member tokens to readable names."""
import os
import subprocess
import sys

PS = r"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe"

SCRIPT = r'''
$d = "D:\steam\steamapps\common\SimplePlanes\SimplePlanes_Data\Managed"
$script:resolved = New-Object 'System.Collections.Generic.HashSet[string]'
$handler = [ResolveEventHandler]{
  param($s, $e)
  $n = ($e.Name).Split(',')[0]
  if(-not $script:resolved.Add($n)) { return $null }
  $p = Join-Path "D:\steam\steamapps\common\SimplePlanes\SimplePlanes_Data\Managed" "$n.dll"
  if(Test-Path $p) { return [System.Reflection.Assembly]::LoadFrom($p) }
  return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($handler)
$asm = [System.Reflection.Assembly]::LoadFrom("$d\Assembly-CSharp.dll")
$flags = [System.Reflection.BindingFlags]'Public,NonPublic,Instance,Static,DeclaredOnly'

function ResolveTok($module, $tok, $kind) {
  try {
    if ($kind -eq 'method') { $m = $module.ResolveMethod($tok); return ($m.DeclaringType.Name + '::' + $m.Name) }
    if ($kind -eq 'field')  { $f = $module.ResolveField($tok);  return ($f.DeclaringType.Name + '::' + $f.Name) }
    if ($kind -eq 'type')   { $t = $module.ResolveType($tok);   return $t.Name }
  } catch { }
  return ('tok ' + $tok)
}

$typeName = $env:SP_TYPE
$methods = $env:SP_METHODS -split ','
$t = $asm.GetType($typeName)
if (-not $t) { Write-Output "TYPE NOT FOUND $typeName"; exit }
foreach ($mn in $methods) {
  $candidates = $t.GetMethods($flags) | Where-Object { $_.Name -eq $mn }
  if (-not $candidates) { Write-Output ("### {0} -> not declared here" -f $mn); continue }
  foreach ($mi in $candidates) {
    Write-Output ("### {0}.{1}({2})" -f $t.Name, $mi.Name, (($mi.GetParameters() | ForEach-Object { $_.ParameterType.Name }) -join ', '))
    $body = $mi.GetMethodBody()
    if (-not $body) { Write-Output '   (no body)'; continue }
    $il = $body.GetILAsByteArray()
    $i = 0
    $opcodes = [System.Reflection.Emit.OpCodes]
    while ($i -lt $il.Length) {
      $op = $il[$i]; $i++
      $name = 'op_' + $op.ToString('x2'); $operand = $null
      if ($op -eq 0xFE) { $op2 = $il[$i]; $i++; $name = 'opfe_' + $op2.ToString('x2') }
      switch ($op) {
        0x28 { $name = 'call';     $tok = [BitConverter]::ToInt32($il, $i); $i += 4; $operand = ResolveTok $mi.Module $tok 'method' }
        0x6F { $name = 'callvirt'; $tok = [BitConverter]::ToInt32($il, $i); $i += 4; $operand = ResolveTok $mi.Module $tok 'method' }
        0x73 { $name = 'newobj';   $tok = [BitConverter]::ToInt32($il, $i); $i += 4; $operand = ResolveTok $mi.Module $tok 'method' }
        0x7E { $name = 'ldsfld';   $tok = [BitConverter]::ToInt32($il, $i); $i += 4; $operand = ResolveTok $mi.Module $tok 'field' }
        0x7B { $name = 'ldfld';    $tok = [BitConverter]::ToInt32($il, $i); $i += 4; $operand = ResolveTok $mi.Module $tok 'field' }
        0x80 { $name = 'stsfld';   $tok = [BitConverter]::ToInt32($il, $i); $i += 4; $operand = ResolveTok $mi.Module $tok 'field' }
        0x7D { $name = 'stfld';    $tok = [BitConverter]::ToInt32($il, $i); $i += 4; $operand = ResolveTok $mi.Module $tok 'field' }
        0x72 { $name = 'ldstr';    $tok = [BitConverter]::ToInt32($il, $i); $i += 4; try { $operand = '"' + $mi.Module.ResolveString($tok) + '"' } catch { $operand = 'str' } }
        0x74 { $name = 'castclass';$tok = [BitConverter]::ToInt32($il, $i); $i += 4; $operand = ResolveTok $mi.Module $tok 'type' }
        0x8C { $name = 'box';      $tok = [BitConverter]::ToInt32($il, $i); $i += 4; $operand = ResolveTok $mi.Module $tok 'type' }
        0x22 { $name = 'ldc.r4';   $operand = [BitConverter]::ToSingle($il, $i); $i += 4 }
        0x23 { $name = 'ldc.r8';   $operand = [BitConverter]::ToDouble($il, $i); $i += 8 }
        0x20 { $name = 'ldc.i4';   $operand = [BitConverter]::ToInt32($il, $i); $i += 4 }
        0x1F { $name = 'ldc.i4.s'; $operand = [sbyte]$il[$i]; $i += 1 }
        0x2B { $name = 'br.s';     $i += 1 }
        0x38 { $name = 'br';       $i += 4 }
        0x39 { $name = 'brfalse';  $i += 4 }
        0x3A { $name = 'brtrue';   $i += 4 }
        0x2C { $name = 'brfalse.s';$i += 1 }
        0x2D { $name = 'brtrue.s'; $i += 1 }
        0x0E { $name = 'ldarg.s';  $operand = $il[$i]; $i += 1 }
        0x11 { $name = 'ldloc.s';  $operand = $il[$i]; $i += 1 }
        0x13 { $name = 'stloc.s';  $operand = $il[$i]; $i += 1 }
      }
      if ($name -match 'call|newobj|ldfld|stfld|ldsfld|stsfld|ldstr|castclass|box|ldc') {
        Write-Output ("   {0,5} {1,-12} {2}" -f $i, $name, $operand)
      }
    }
  }
}
'''

path = os.path.join(os.environ.get("TEMP", "."), "sp_il.py.ps1")
open(path, "w", encoding="utf-8").write(SCRIPT)

env = dict(os.environ)
env["SP_TYPE"] = sys.argv[1]
env["SP_METHODS"] = sys.argv[2]
r = subprocess.run([PS, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", path],
                   capture_output=True, text=True, env=env, encoding="utf-8", errors="replace")
print(r.stdout)
if r.stderr:
    print("STDERR", r.stderr[:1200])
