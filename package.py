from pathlib import Path
import zipfile,hashlib,xml.etree.ElementTree as ET
p=Path(__file__).resolve().parent
out=p.parents[1]/'outputs'
version=ET.parse(p/'TriBiomeConvergence.csproj').findtext('PropertyGroup/Version')
dll='TriBiomeConvergence.dll'
def digest(f):return hashlib.sha256(f.read_bytes()).hexdigest()
files={e:p/'bin'/e/dll for e in ['Gameplay','Full']}
known=[digest(f) for f in files.values() ]+['DB97939203FE9C2437C96372E646633398CE136E7E73D3CA755F699F4826E15B','A2462BD1A0306842BE7E83AB7D0865AFBAD4A2EB2A1E92E4AF55C9154C8242EF','D7E403CB88DE82C099ADA152162384115AB8D67EA2CAECC98F2A23DEFD4F39D3','41A13F0094DF53CF6AD1CE34131D119B901D403E8691C05551FE74508BCFF0CC','4A273143419FE84D423C85156AA3A7D49ED2D4EACAD0A0929FB2B6F0397AE80A','76758503EF3FAF3DDD1A2C87DB6287F8012D655BDA3374ACCE95B62DA6B83005','B53E1E4204E67F8C5DA3E27F487FAE88DE5321C2138ED458F85419022073A327']
maps=list((out/'TriBiome-Map/Maps').glob('tribiome073test.cok*'))
assert len(maps)==2
for e,f in files.items():
 ps=r"""
$ErrorActionPreference='Stop';
function Digest($path){[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([IO.File]::ReadAllBytes($path))).Replace('-','')};
if(Get-Process Cities2 -ErrorAction SilentlyContinue){throw 'Close Cities Skylines II first.'};
$game=Join-Path $env:USERPROFILE 'AppData\LocalLow\Colossal Order\Cities Skylines II';
$dir=Join-Path $game 'mods\TriBiomeLocalTest';
$src=Join-Path $PWD 'Content\TriBiomeConvergence.dll';
$dest=Join-Path $dir 'TriBiomeConvergence.dll';
$hash='HASH';
if((Digest $src) -ne $hash){throw 'Extract the complete ZIP first.'};
$old=Digest $dest;
if($old -notin KNOWN){throw 'Unrecognized installed version. No changes made.'};
""".replace('HASH',digest(f)).replace('KNOWN',','.join(repr(i) for i in known))
 if e=='Full':
  ps+=r"""
$root=Join-Path $game 'Maps';
$hits=@(Get-ChildItem $root -Filter tribiome073test.cok -Recurse -File);
if($hits.Count -gt 1){throw 'Multiple TriBiome maps found.'};
if($hits.Count){$folder=$hits[0].DirectoryName}else{$users=@(Get-ChildItem $root -Directory | Where-Object Name -Match '^\d+$');if($users.Count -ne 1){throw 'Cannot identify map profile.'};$folder=$users[0].FullName};
$pairs=@();
"""
  for m in maps:
   ps+=f"$file=Join-Path $PWD 'Maps\\{m.name}';$to=Join-Path $folder '{m.name}';if((Digest $file) -ne '{digest(m)}'){{throw 'Invalid map package'}};if(Test-Path -LiteralPath $to){{if((Digest $to) -ne (Digest $file)){{throw 'Existing map differs. Preserved.'}}}}else{{$pairs+=@{{src=$file;dst=$to}}}};"
  ps+="foreach($pair in $pairs){[IO.File]::Copy($pair.src,$pair.dst)};"
 ps+=r"""
if($old -ne $hash){
$tmp=Join-Path $dir ([IO.Path]::GetRandomFileName());
$backup=Join-Path $PWD ('TriBiome-'+[guid]::NewGuid()+'.bak');
[IO.File]::Copy($src,$tmp);
if((Digest $tmp) -ne $hash){throw 'Copy failed'};
[IO.File]::Replace($tmp,$dest,$backup);
Write-Host 'Backup:' $backup};
if((Digest $dest) -ne $hash){throw 'Verification failed'};
"""+f"Write-Host 'Verified {e} {version}'"
 cmd='@echo off\r\nsetlocal\r\ncd /d "%~dp0"\r\npowershell.exe -NoProfile -NonInteractive -Command "'+' '.join(ps.splitlines())+'"\r\npause\r\n'
 z=out/f'TriBiome-{e}-{version}-Update.zip'
 with zipfile.ZipFile(z,'w',zipfile.ZIP_DEFLATED) as a:
  a.write(f,'Content/'+dll)
  a.writestr('Install.cmd',cmd)
  if e=='Full':
   for m in maps:a.write(m,'Maps/'+m.name)
 with zipfile.ZipFile(z) as a:
  assert a.testzip() is None
  print(z.name,z.stat().st_size,a.namelist())


