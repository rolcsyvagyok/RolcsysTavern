using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
public static class Compiler {
  public static string[] Run(string srcDirs, string refDirs, string extraRefs, string outPath, bool exe) {
    var po = new CSharpParseOptions(LanguageVersion.CSharp12);
    var trees = srcDirs.Split(';').Where(d => d != "").SelectMany(d => File.Exists(d) ? new[]{d} : Directory.GetFiles(d, "*.cs", SearchOption.AllDirectories))
      .Where(f => !f.Contains("/obj/") && !f.Contains("/bin/"))
      .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), po, f)).ToList();
    var skip = new[]{"Microsoft.PowerShell","System.Management.Automation","pwrshplugin","PowerShell","Microsoft.Management","Microsoft.WSMan","mi.","Microsoft.ApplicationInsights","Json.More","JsonPointer","JsonSchema","Markdig","Namotion","NJsonSchema","Newtonsoft","Microsoft.CodeAnalysis","Microsoft.Extensions","Microsoft.Win32.Registry.AccessControl"};
    var refs = new List<MetadataReference>();
    foreach (var d in refDirs.Split(';').Where(x => x != ""))
      foreach (var f in Directory.GetFiles(d, "*.dll")) {
        var n = Path.GetFileName(f);
        if (skip.Any(s => n.StartsWith(s))) continue;
        try { System.Reflection.AssemblyName.GetAssemblyName(f); refs.Add(MetadataReference.CreateFromFile(f)); } catch {}
      }
    foreach (var r in extraRefs.Split(';').Where(x => x != "")) refs.Add(MetadataReference.CreateFromFile(r));
    var opts = new CSharpCompilationOptions(exe ? OutputKind.WindowsApplication : OutputKind.DynamicallyLinkedLibrary).WithAllowUnsafe(true);
    var comp = CSharpCompilation.Create(Path.GetFileNameWithoutExtension(outPath), trees, refs, opts);
    using var fs = File.Create(outPath);
    var res = comp.Emit(fs);
    return res.Diagnostics.Where(x => x.Severity == DiagnosticSeverity.Error).Select(x => x.ToString()).ToArray();
  }
}
