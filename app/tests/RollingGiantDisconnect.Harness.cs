using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using CEGACompany;

namespace Unity.Netcode {
 public class NetworkManager {
  public bool Destroyed;
  public bool Host, Server;
  public bool IsHost { get { return Host; } }
  public bool IsServer { get { return Server; } }
  public static bool operator ==(NetworkManager a, NetworkManager b) {
   if (ReferenceEquals(a,null) || (!ReferenceEquals(a,null) && a.Destroyed))
    return ReferenceEquals(b,null) || b.Destroyed;
   return ReferenceEquals(a,b);
  }
  public static bool operator !=(NetworkManager a, NetworkManager b) { return !(a==b); }
  public override bool Equals(object o) { return ReferenceEquals(this,o); }
  public override int GetHashCode() { return base.GetHashCode(); }
 }
}
namespace HarmonyLib {
 public class CodeInstruction {
  public OpCode opcode; public object operand;
  public CodeInstruction(OpCode op, object value) { opcode=op; operand=value; }
 }
 public class Harmony {}
 public static class AccessTools {
  public static MethodInfo PropertyGetter(Type t,string n) { return t.GetProperty(n).GetGetMethod(); }
  public static MethodInfo Method(Type t,string n) { return t.GetMethod(n,BindingFlags.Static|BindingFlags.NonPublic); }
  public static Type TypeByName(string n) { return null; }
  public static MethodInfo DeclaredMethod(Type t,string n,Type[] args) { return null; }
 }
}
namespace CEGACompany {
 internal static class PatchTarget {
  internal static void Apply(HarmonyLib.Harmony h,Type t,MethodInfo m,string transpiler) {}
 }
}
class Fixture {
 static void Check(bool ok) { if(!ok) throw new Exception("Assertion failed"); }
 static void Main() {
  var m=new Unity.Netcode.NetworkManager {Host=true,Server=true};
  Check(!RollingGiantDisconnectFix.IsHostAvailable(null) && !RollingGiantDisconnectFix.IsServerAvailable(null));
  Check(RollingGiantDisconnectFix.IsHostAvailable(m) && RollingGiantDisconnectFix.IsServerAvailable(m));
  m.Destroyed=true;
  Check(!RollingGiantDisconnectFix.IsHostAvailable(m) && !RollingGiantDisconnectFix.IsServerAvailable(m));
  var t=typeof(Unity.Netcode.NetworkManager);
  var code=new[]{new HarmonyLib.CodeInstruction(OpCodes.Callvirt,t.GetProperty("IsHost").GetGetMethod()),
   new HarmonyLib.CodeInstruction(OpCodes.Callvirt,t.GetProperty("IsServer").GetGetMethod())};
  var result=new List<HarmonyLib.CodeInstruction>(RollingGiantDisconnectFix.GuardNetworkChecks(code));
  Check(result.Count==2 && result[0].opcode==OpCodes.Call && result[1].opcode==OpCodes.Call);
  Check(((MethodInfo)result[0].operand).Name=="IsHostAvailable" && ((MethodInfo)result[1].operand).Name=="IsServerAvailable");
  bool rejected=false;
  try { RollingGiantDisconnectFix.GuardNetworkChecks(new HarmonyLib.CodeInstruction[0]); } catch(InvalidProgramException) { rejected=true; }
  Check(rejected);
  Console.WriteLine("PASS: RollingGiant missing manager and guarded network checks.");
 }
}
