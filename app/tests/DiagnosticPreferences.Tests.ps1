param([string]$ReleaseRoot=(Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference='Stop'
$ReleaseRoot=(Resolve-Path -LiteralPath $ReleaseRoot).ProviderPath
$fixture=Join-Path $env:TEMP ('diagnostic-preference-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
$compiler=Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
$exe=Join-Path $fixture 'Preferences.exe'
$source=Join-Path $fixture 'Check.cs'
@'
using System;
using System.IO;
using CEGACompany;
class Check {
 static void Main(){
  Expect(DiagnosticPreference.ReadUpload("{\"upload\":false}")==false,"compact false");
  Expect(DiagnosticPreference.ReadUpload("{ \"upload\" : false }")==false,"spaced false");
  Expect(DiagnosticPreference.ReadUpload("{ \"upload\" : true, \"note\" : \"keep\" }")==true,"spaced true");
  Expect(DiagnosticPreference.ReadUpload("{ \"note\" : { \"upload\" : false }, \"upload\" : true }")==true,"nested key ignored");
  Expect(DiagnosticPreference.ReadUpload("{")==null,"corrupt");
  Expect(DiagnosticPreference.ReadUpload("{\"upload\":true,}")==null,"trailing comma");
  Expect(DiagnosticPreference.ReadUpload("{\"upload\":true} garbage")==null,"trailing garbage");
  Expect(DiagnosticPreference.ReadUpload("{\"upload\":false,\"upload\":true}")==null,"duplicate key");
  Expect(DiagnosticPreference.Evaluate(false,"Full",true,"{ \"upload\" : true }")==DiagnosticPreference.Decision.WriteDisabled,"cfg off stores the opt-out");
  Expect(DiagnosticPreference.Evaluate(true,"Off",true,"{ \"upload\" : true }")==DiagnosticPreference.Decision.WriteDisabled,"mode off stores the opt-out");
  Expect(DiagnosticPreference.Evaluate(true,"Full",true,"{\"upload\":true,}")==DiagnosticPreference.Decision.Deny,"broken json stays off");
  Expect(DiagnosticPreference.Evaluate(false,"Off",false,null)==DiagnosticPreference.Decision.WriteDisabled,"missing file may record false");
  Expect(DiagnosticPreference.Evaluate(true,"Full",true,"{ \"upload\" : false }")==DiagnosticPreference.Decision.MirrorOff,"preference false blocks");
  Expect(DiagnosticPreference.Evaluate(true,"Full",true,"{")==DiagnosticPreference.Decision.Deny,"corrupt fails closed");
  Expect(DiagnosticPreference.Evaluate(true,"Full",true,"{ \"upload\" : true }")==DiagnosticPreference.Decision.Allow,"both on");
  Expect(DiagnosticPreference.Evaluate(true,"Full",false,null)==DiagnosticPreference.Decision.Deny,"missing preference defaults off");
  string folder=Path.Combine(Path.GetTempPath(),"cega-pref-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  Expect(DiagnosticPreference.ReadToken(folder)==null,"no token defaults off");
  File.WriteAllText(Path.Combine(folder,"install-token"),new string('a',64));
  Expect(DiagnosticPreference.ReadToken(folder)==new string('a',64),"valid per-install token");
  string path=Path.Combine(folder,"Preferences.json");
  File.WriteAllText(path,"{\"upload\":true}");
  string temp=path+".tmp";
  File.WriteAllText(temp,"{\"upload\":false}");
  File.Replace(temp,path,null);
  Expect(File.ReadAllText(path).Contains("false")&&!File.Exists(temp),"atomic replace");
  Console.WriteLine("PASS: diagnostic preference parser");
 }
 static void Expect(bool ok,string message){ if(!ok) throw new Exception(message); }
}
'@ | Set-Content -LiteralPath $source -Encoding UTF8
& $compiler /nologo /target:exe ('/out:'+$exe) $source (Join-Path $ReleaseRoot 'source/CEGADiagnosticPreferences.cs')
if ($LASTEXITCODE -ne 0) { throw 'Preference fixture compilation failed.' }
& $exe
if ($LASTEXITCODE -ne 0) { throw 'Preference fixture failed.' }
