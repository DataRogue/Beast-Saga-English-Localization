// Dumps the public shape of the game's interop assemblies so we can read the
// game's API without running it.
//   apidump <game root> list <assembly regex>            -> type names
//   apidump <game root> types <assembly regex> <type regex>  -> members
//   apidump <game root> find <member regex>              -> Type.Member across all
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

Console.OutputEncoding = Encoding.UTF8;
if (args.Length < 3) { Console.Error.WriteLine("usage: apidump <game root> list|types|find ..."); return 1; }
string root = args[0], mode = args[1];
var interop = Path.Combine(root, "BepInEx", "interop");
var paths = new List<string>();
paths.AddRange(Directory.GetFiles(interop, "*.dll"));
paths.AddRange(Directory.GetFiles(Path.Combine(root, "BepInEx", "core"), "*.dll"));
foreach (var p in Directory.GetFiles(Path.Combine(root, "dotnet"), "*.dll"))
    if (!paths.Any(x => Path.GetFileName(x).Equals(Path.GetFileName(p), StringComparison.OrdinalIgnoreCase))) paths.Add(p);
var mlc = new MetadataLoadContext(new PathAssemblyResolver(paths), "System.Private.CoreLib");

string T(Type t)
{
    try
    {
        if (t.IsGenericParameter) return t.Name;
        if (t.IsArray) return T(t.GetElementType()) + "[]";
        if (t.IsByRef) return "ref " + T(t.GetElementType());
        if (t.IsGenericType)
            return t.Name.Split('`')[0] + "<" + string.Join(",", t.GetGenericArguments().Select(T)) + ">";
        return t.Name;
    }
    catch { return "?"; }
}
IEnumerable<Type> Types(Assembly a)
{
    try { return a.GetTypes(); }
    catch (ReflectionTypeLoadException e) { return e.Types.Where(x => x != null); }
}
string Sig(MethodBase m)
{
    string ps;
    try { ps = string.Join(", ", m.GetParameters().Select(p => T(p.ParameterType) + " " + p.Name)); } catch { ps = "?"; }
    string ret = "";
    try { if (m is MethodInfo mi) ret = T(mi.ReturnType) + " "; } catch { ret = "? "; }
    return (m.IsStatic ? "static " : "") + ret + m.Name + "(" + ps + ")";
}
const BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
bool Skip(string n) => n.StartsWith("NativeMethodInfoPtr_") || n.StartsWith("NativeFieldInfoPtr_") || n.StartsWith("Il2CppInternals_") || n == "Il2CppClassPointerStore";

var asmRe = new Regex(mode == "find" ? "." : args[2], RegexOptions.IgnoreCase);
foreach (var p in Directory.GetFiles(interop, "*.dll").OrderBy(x => x))
{
    if (!asmRe.IsMatch(Path.GetFileNameWithoutExtension(p))) continue;
    Assembly a;
    try { a = mlc.LoadFromAssemblyPath(p); } catch (Exception e) { Console.WriteLine("!! " + p + " " + e.Message); continue; }
    if (mode == "list")
    {
        foreach (var t in Types(a).OrderBy(x => x.FullName))
        {
            string b = ""; try { b = t.BaseType == null ? "" : " : " + T(t.BaseType); } catch { }
            Console.WriteLine(a.GetName().Name + "\t" + t.FullName + b + (t.IsEnum ? " [enum]" : ""));
        }
    }
    else if (mode == "types")
    {
        var tre = new Regex(args[3], RegexOptions.IgnoreCase);
        foreach (var t in Types(a).Where(x => tre.IsMatch(x.FullName ?? "")).OrderBy(x => x.FullName))
        {
            string b = ""; try { b = t.BaseType == null ? "" : " : " + T(t.BaseType); } catch { }
            Console.WriteLine("\n== " + a.GetName().Name + " :: " + t.FullName + b);
            if (t.IsEnum)
            {
                try { foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Static)) Console.WriteLine("  " + f.Name + " = " + f.GetRawConstantValue()); } catch { }
                continue;
            }
            try { foreach (var pr in t.GetProperties(BF)) Console.WriteLine("  P " + T(pr.PropertyType) + " " + pr.Name + (pr.CanWrite ? " {get;set;}" : " {get;}")); } catch (Exception e) { Console.WriteLine("  !props " + e.Message); }
            try { foreach (var m in t.GetConstructors(BF)) Console.WriteLine("  C " + Sig(m)); } catch { }
            try { foreach (var m in t.GetMethods(BF).Where(m => !m.IsSpecialName)) Console.WriteLine("  M " + Sig(m)); } catch (Exception e) { Console.WriteLine("  !methods " + e.Message); }
            try { foreach (var f in t.GetFields(BF).Where(f => !Skip(f.Name))) Console.WriteLine("  F " + (f.IsStatic ? "static " : "") + T(f.FieldType) + " " + f.Name); } catch { }
        }
    }
    else if (mode == "find")
    {
        var mre = new Regex(args[2], RegexOptions.IgnoreCase);
        foreach (var t in Types(a))
        {
            try
            {
                foreach (var m in t.GetMethods(BF).Where(m => mre.IsMatch(m.Name)))
                    Console.WriteLine(a.GetName().Name + "\t" + t.FullName + "\t" + Sig(m));
            }
            catch { }
        }
    }
}
return 0;
