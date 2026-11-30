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
$t = $asm.GetType($env:DTYPE)
$flags = [System.Reflection.BindingFlags]'Public,NonPublic,Instance,Static,DeclaredOnly'
foreach($mn in ($env:DMETHOD -split ",")){
  $m = $t.GetMethod($mn, $flags)
  Write-Host "===== $mn ====="
  foreach($il in $m.GetMethodBody().GetILAsByteArray()){ }
  $bytes = $m.GetMethodBody().GetILAsByteArray()
  $i = 0
  while($i -lt $bytes.Length){
    $op = $bytes[$i]; $i++
    $name = $null; $operand = $null
    if($op -eq 0xFE){ $op2 = $bytes[$i]; $i++; $name = "FE$($op2.ToString('x2'))" }
    else {
      switch($op){
        0x28 {$name="call"; $tok=[BitConverter]::ToInt32($bytes,$i); $i+=4; try{$operand=$m.Module.ResolveMethod($tok).DeclaringType.Name+"::"+$m.Module.ResolveMethod($tok).Name}catch{"tok $tok"}; break}
        0x6F {$name="callvirt"; $tok=[BitConverter]::ToInt32($bytes,$i); $i+=4; try{$operand=$m.Module.ResolveMethod($tok).DeclaringType.Name+"::"+$m.Module.ResolveMethod($tok).Name}catch{"tok $tok"}; break}
        0x73 {$name="newobj"; $tok=[BitConverter]::ToInt32($bytes,$i); $i+=4; try{$operand=$m.Module.ResolveMethod($tok).DeclaringType.Name+"::"+$m.Module.ResolveMethod($tok).Name}catch{"tok $tok"}; break}
        0x7E {$name="ldsfld"; $tok=[BitConverter]::ToInt32($bytes,$i); $i+=4; try{$operand=$m.Module.ResolveField($tok).DeclaringType.Name+"::"+$m.Module.ResolveField($tok).Name}catch{"tok $tok"}; break}
        0x7B {$name="ldfld"; $tok=[BitConverter]::ToInt32($bytes,$i); $i+=4; try{$operand=$m.Module.ResolveField($tok).DeclaringType.Name+"::"+$m.Module.ResolveField($tok).Name}catch{"tok $tok"}; break}
        0x80 {$name="stsfld"; $tok=[BitConverter]::ToInt32($bytes,$i); $i+=4; try{$operand=$m.Module.ResolveField($tok).DeclaringType.Name+"::"+$m.Module.ResolveField($tok).Name}catch{"tok $tok"}; break}
        0x7D {$name="stfld"; $tok=[BitConverter]::ToInt32($bytes,$i); $i+=4; try{$operand=$m.Module.ResolveField($tok).DeclaringType.Name+"::"+$m.Module.ResolveField($tok).Name}catch{"tok $tok"}; break}
        0x72 {$name="ldstr"; $tok=[BitConverter]::ToInt32($bytes,$i); $i+=4; try{$operand='"'+$m.Module.ResolveString($tok)+'"'}catch{"tok $tok"}; break}
        0x20 {$name="ldc.i4"; $i+=4; $operand="int"; break}
        0x22 {$name="ldc.r4"; $operand=[BitConverter]::ToSingle($bytes,$i); $i+=4; break}
        0x23 {$name="ldc.r8"; $operand=[BitConverter]::ToDouble($bytes,$i); $i+=8; break}
        0x2B {$name="br.s"; $i+=1; break}
        0x1F {$name="ldc.i4.s"; $operand=$bytes[$i]; $i+=1; break}
        0x0E {$name="ldarg.s"; $operand=$bytes[$i]; $i+=1; break}
        0x11 {$name="ldloc.s"; $operand=$bytes[$i]; $i+=1; break}
        0x13 {$name="stloc.s"; $operand=$bytes[$i]; $i+=1; break}
        default { $name = "op_"+$op.ToString('x2') }
      }
    }
    if($name -match 'call|newobj|ldfld|ldflda|ldftn|stfld|ldsfld|stsfld|ldstr|ldc\.r|ldc\.i4$'){ Write-Host ("{0,4} {1,-10} {2}" -f ($i), $name, $operand) }
  }
}

