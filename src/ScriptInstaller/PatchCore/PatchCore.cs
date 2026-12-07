using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

/// <summary>
/// IL patches for the script installer. Targets .NET Framework so it can be loaded
/// from Windows PowerShell 5.1 (no extra runtime needed on the user's machine).
/// </summary>
public static class PatchCore
{
    public static string PatchAll(string managedDir)
    {
        if (!Directory.Exists(managedDir))
            throw new DirectoryNotFoundException("Managed folder not found: " + managedDir);

        var log = new List<string>();
        string data = Path.Combine(managedDir, "Biofactory.Data.dll");
        string tools = Path.Combine(managedDir, "Biofactory.Tools.dll");
        string world = Path.Combine(managedDir, "Biofactory.World.dll");

        foreach (var f in new[] { data, tools, world })
            if (!File.Exists(f)) throw new FileNotFoundException("Missing game file: " + f);

        string ui0 = Path.Combine(managedDir, "Biofactory.UI.dll");
        string core0 = Path.Combine(managedDir, "Biofactory.Core.dll");
        Backup(data); Backup(tools); Backup(world);
        if (File.Exists(ui0)) Backup(ui0);
        if (File.Exists(core0)) Backup(core0);

        log.Add("Data.dll : " + PatchData(data));
        log.Add("Tools.dll: " + PatchTools(tools));
        log.Add("World.dll: " + PatchWorld(world));
        log.Add("Clipboard : " + PatchClipboard(tools));

        string ui = Path.Combine(managedDir, "Biofactory.UI.dll");
        string core = Path.Combine(managedDir, "Biofactory.Core.dll");
        log.Add("UI.dll    : " + PatchCodex(ui));
        log.Add("Core.dll  : " + PatchCursorEarly(core));
        return string.Join(Environment.NewLine, log);
    }

    private static void Backup(string path)
    {
        string bak = path + ".vanilla.bak";
        if (!File.Exists(bak)) File.Copy(path, bak);
    }

    private static void Save(AssemblyDefinition asm, string path)
    {
        string tmp = path + ".qol.tmp";
        asm.Write(tmp, new WriterParameters());
        File.Copy(tmp, path, true);
        File.Delete(tmp);
    }

    // ---------------- Biofactory.Data.dll : mod loader ----------------

    private static string PatchData(string path)
    {
        var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true });
        var mod = asm.MainModule;

        if (mod.Types.Any(t => t.Methods.Any(m => m.HasBody &&
                m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (i.Operand as string) == "TerraformToolTiers.Bootstrap"))))
            return "already patched";

        var type = mod.GetType("DataRegistryManager");
        var awake = type?.Methods.FirstOrDefault(m => m.Name == "Awake" && m.HasBody);
        if (awake == null) throw new Exception("DataRegistryManager.Awake not found (wrong game version?)");

        var body = awake.Body;
        var il = body.GetILProcessor();
        var first = body.Instructions[0];

        var corlib = mod.TypeSystem.CoreLibrary;
        TypeReference Ref(string ns, string name) { return new TypeReference(ns, name, mod, corlib); }

        var appDomain = Ref("System", "AppDomain");
        var mCurrentDomain = new MethodReference("get_CurrentDomain", appDomain, appDomain) { HasThis = false };
        var mBaseDir = new MethodReference("get_BaseDirectory", mod.TypeSystem.String, appDomain) { HasThis = true };

        var assemblyType = Ref("System.Reflection", "Assembly");
        var mLoadFrom = new MethodReference("LoadFrom", assemblyType, assemblyType) { HasThis = false };
        mLoadFrom.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));

        var typeType = Ref("System", "Type");
        var methodInfoType = Ref("System.Reflection", "MethodInfo");
        var methodBaseType = Ref("System.Reflection", "MethodBase");

        var mGetType = new MethodReference("GetType", typeType, assemblyType) { HasThis = true };
        mGetType.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
        var mGetMethod = new MethodReference("GetMethod", methodInfoType, typeType) { HasThis = true };
        mGetMethod.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
        var mInvoke = new MethodReference("Invoke", mod.TypeSystem.Object, methodBaseType) { HasThis = true };
        mInvoke.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Object));
        mInvoke.Parameters.Add(new ParameterDefinition(new ArrayType(mod.TypeSystem.Object)));

        var mConcat = new MethodReference("Concat", mod.TypeSystem.String, Ref("System", "String")) { HasThis = false };
        mConcat.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
        mConcat.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));

        var exceptionType = Ref("System", "Exception");
        var mToString = new MethodReference("ToString", mod.TypeSystem.String, exceptionType) { HasThis = true };

        var coreRef = mod.AssemblyReferences.First(r => r.Name == "UnityEngine.CoreModule");
        var debugType = new TypeReference("UnityEngine", "Debug", mod, coreRef);
        var mLog = new MethodReference("Log", mod.TypeSystem.Void, debugType) { HasThis = false };
        mLog.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Object));

        var tryInstrs = new[]
        {
            il.Create(OpCodes.Call, mCurrentDomain),
            il.Create(OpCodes.Callvirt, mBaseDir),
            il.Create(OpCodes.Ldstr, "\\Biofactory_Data\\Managed\\TerraformToolTiers.dll"),
            il.Create(OpCodes.Call, mConcat),
            il.Create(OpCodes.Call, mLoadFrom),
            il.Create(OpCodes.Ldstr, "TerraformToolTiers.Bootstrap"),
            il.Create(OpCodes.Callvirt, mGetType),
            il.Create(OpCodes.Ldstr, "Init"),
            il.Create(OpCodes.Callvirt, mGetMethod),
            il.Create(OpCodes.Ldnull),
            il.Create(OpCodes.Ldnull),
            il.Create(OpCodes.Callvirt, mInvoke),
            il.Create(OpCodes.Pop),
            il.Create(OpCodes.Leave, first),
            il.Create(OpCodes.Nop),
        };

        var exVar = new VariableDefinition(exceptionType);
        body.Variables.Add(exVar);
        var hStloc = il.Create(OpCodes.Stloc, exVar);
        var hLdstr = il.Create(OpCodes.Ldstr, "[TerraformTiers] loader failed: ");
        var hLdloc = il.Create(OpCodes.Ldloc, exVar);
        var hToString = il.Create(OpCodes.Callvirt, mToString);
        var hConcat = il.Create(OpCodes.Call, mConcat);
        var hLog = il.Create(OpCodes.Call, mLog);
        var hLeave = il.Create(OpCodes.Leave, first);

        foreach (var ins in tryInstrs) il.InsertBefore(first, ins);
        foreach (var ins in new[] { hStloc, hLdstr, hLdloc, hToString, hConcat, hLog, hLeave })
            il.InsertBefore(first, ins);

        body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
        {
            TryStart = tryInstrs[0],
            TryEnd = tryInstrs[tryInstrs.Length - 1],
            HandlerStart = hStloc,
            HandlerEnd = first,
            CatchType = exceptionType,
        });

        Save(asm, path);
        return "patched";
    }

    // ---------------- Biofactory.Tools.dll : selection limit ----------------

    private static string PatchTools(string path)
    {
        var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true });
        var mod = asm.MainModule;
        var type = mod.GetType("Biofactory.Tools.CopyToolSystem");
        var method = type?.Methods.FirstOrDefault(m => m.Name == "UpdateSelecting" && m.HasBody);
        if (method == null) throw new Exception("CopyToolSystem.UpdateSelecting not found (wrong game version?)");

        if (method.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_I4 && i.Operand is int v && v == 255))
            return "already patched";

        int patched = 0;
        foreach (var ins in method.Body.Instructions)
        {
            if (ins.OpCode == OpCodes.Ldc_I4_S && (sbyte)ins.Operand == 31)
            {
                ins.OpCode = OpCodes.Ldc_I4;
                ins.Operand = 255;
                patched++;
            }
        }
        if (patched == 0) throw new Exception("selection limit constant not found (wrong game version?)");

        Save(asm, path);
        return "patched";
    }


    // ---------------- Biofactory.UI.dll : codex shows locked recipes ----------------

    private static string PatchCodex(string path)
    {
        if (!File.Exists(path)) return "skipped (file missing)";
        var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true });
        var mod = asm.MainModule;
        var type = mod.GetType("CodexUnlockRules");
        var method = type?.Methods.FirstOrDefault(m => m.Name == "IsUnlocked" && m.Parameters.Count == 2 && m.HasBody);
        if (method == null) throw new Exception("CodexUnlockRules.IsUnlocked(Quest, Tech) not found (wrong game version?)");

        if (method.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (i.Operand as string) == "qol.codexHidden"))
            return "already patched";

        var coreRef = mod.AssemblyReferences.FirstOrDefault(r => r.Name == "Biofactory.Core");
        if (coreRef == null) throw new Exception("Biofactory.Core reference not found in UI.dll");

        var settings = new TypeReference("", "SettingsValues", mod, coreRef);
        var getInt = new MethodReference("GetInt", mod.TypeSystem.Int32, settings) { HasThis = false };
        getInt.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
        getInt.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Int32));

        var il = method.Body.GetILProcessor();
        var first = method.Body.Instructions[0];
        var skip = Instruction.Create(OpCodes.Nop);
        foreach (var ins in new[]
        {
            Instruction.Create(OpCodes.Ldstr, "qol.codexHidden"),
            Instruction.Create(OpCodes.Ldc_I4_0),
            Instruction.Create(OpCodes.Call, getInt),
            Instruction.Create(OpCodes.Ldc_I4_1),
            Instruction.Create(OpCodes.Bne_Un, skip),
            Instruction.Create(OpCodes.Ldc_I4_1),
            Instruction.Create(OpCodes.Ret),
            skip,
        }) il.InsertBefore(first, ins);

        Save(asm, path);
        return "patched";
    }

    // ---------------- Biofactory.Core.dll : load the mod in the main menu ----------------

    private static string PatchCursorEarly(string path)
    {
        if (!File.Exists(path)) return "skipped (file missing)";
        var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true });
        var mod = asm.MainModule;
        var type = mod.GetType("SoftwareCursorSpike");
        var method = type?.Methods.FirstOrDefault(m => m.Name == "Create" && m.HasBody);
        if (method == null) throw new Exception("SoftwareCursorSpike.Create not found (wrong game version?)");

        if (method.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (i.Operand as string) == "TerraformToolTiers.Bootstrap"))
            return "already patched";

        InjectLoader(mod, method);
        Save(asm, path);
        return "patched";
    }

    private static void InjectLoader(ModuleDefinition mod, MethodDefinition method)
    {
        var body = method.Body;
        var il = body.GetILProcessor();
        var first = body.Instructions[0];
        var corlib = mod.TypeSystem.CoreLibrary;

        TypeReference Ref(string ns, string name) { return new TypeReference(ns, name, mod, corlib); }

        var appDomain = Ref("System", "AppDomain");
        var mCurrentDomain = new MethodReference("get_CurrentDomain", appDomain, appDomain) { HasThis = false };
        var mBaseDir = new MethodReference("get_BaseDirectory", mod.TypeSystem.String, appDomain) { HasThis = true };
        var assemblyType = Ref("System.Reflection", "Assembly");
        var mLoadFrom = new MethodReference("LoadFrom", assemblyType, assemblyType) { HasThis = false };
        mLoadFrom.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
        var typeType = Ref("System", "Type");
        var methodInfoType = Ref("System.Reflection", "MethodInfo");
        var methodBaseType = Ref("System.Reflection", "MethodBase");
        var mGetType = new MethodReference("GetType", typeType, assemblyType) { HasThis = true };
        mGetType.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
        var mGetMethod = new MethodReference("GetMethod", methodInfoType, typeType) { HasThis = true };
        mGetMethod.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
        var mInvoke = new MethodReference("Invoke", mod.TypeSystem.Object, methodBaseType) { HasThis = true };
        mInvoke.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Object));
        mInvoke.Parameters.Add(new ParameterDefinition(new ArrayType(mod.TypeSystem.Object)));
        var mConcat = new MethodReference("Concat", mod.TypeSystem.String, Ref("System", "String")) { HasThis = false };
        mConcat.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));
        mConcat.Parameters.Add(new ParameterDefinition(mod.TypeSystem.String));

        var tryInstrs = new[]
        {
            il.Create(OpCodes.Call, mCurrentDomain),
            il.Create(OpCodes.Callvirt, mBaseDir),
            il.Create(OpCodes.Ldstr, "\\Biofactory_Data\\Managed\\TerraformToolTiers.dll"),
            il.Create(OpCodes.Call, mConcat),
            il.Create(OpCodes.Call, mLoadFrom),
            il.Create(OpCodes.Ldstr, "TerraformToolTiers.Bootstrap"),
            il.Create(OpCodes.Callvirt, mGetType),
            il.Create(OpCodes.Ldstr, "Init"),
            il.Create(OpCodes.Callvirt, mGetMethod),
            il.Create(OpCodes.Ldnull),
            il.Create(OpCodes.Ldnull),
            il.Create(OpCodes.Callvirt, mInvoke),
            il.Create(OpCodes.Pop),
            il.Create(OpCodes.Leave, first),
            il.Create(OpCodes.Nop),
        };

        var exceptionType = Ref("System", "Exception");
        var exVar = new VariableDefinition(exceptionType);
        body.Variables.Add(exVar);
        var handler = new[]
        {
            il.Create(OpCodes.Stloc, exVar),
            il.Create(OpCodes.Leave, first),
        };

        foreach (var ins in tryInstrs) il.InsertBefore(first, ins);
        foreach (var ins in handler) il.InsertBefore(first, ins);
        body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
        {
            TryStart = tryInstrs[0],
            TryEnd = tryInstrs[tryInstrs.Length - 1],
            HandlerStart = handler[0],
            HandlerEnd = first,
            CatchType = exceptionType,
        });
    }

    // ---------------- keep the copy buffer after closing the tool ----------------

    private static string PatchClipboard(string path)
    {
        var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true });
        var mod = asm.MainModule;
        var type = mod.GetType("Biofactory.Tools.CopyToolSystem");
        var method = type?.Methods.FirstOrDefault(m => m.Name == "DisableBuilding" && m.HasBody);
        if (method == null) throw new Exception("CopyToolSystem.DisableBuilding not found (wrong game version?)");

        var instrs = method.Body.Instructions;
        int removed = 0;
        for (int i = 2; i < instrs.Count; i++)
        {
            if (instrs[i].OpCode == OpCodes.Stfld && instrs[i].Operand is FieldReference f && f.Name == "_blueprint"
                && instrs[i - 1].OpCode == OpCodes.Ldnull
                && (instrs[i - 2].OpCode == OpCodes.Ldarg_0 || instrs[i - 2].OpCode == OpCodes.Ldarg))
            {
                instrs[i].OpCode = OpCodes.Nop; instrs[i].Operand = null;
                instrs[i - 1].OpCode = OpCodes.Nop; instrs[i - 1].Operand = null;
                instrs[i - 2].OpCode = OpCodes.Nop; instrs[i - 2].Operand = null;
                removed++;
                break;
            }
        }
        if (removed == 0) return "already patched";

        Save(asm, path);
        return "patched";
    }

    // ---------------- Biofactory.World.dll : hard rock ----------------

    private static ModuleDefinition LoadModule(string path)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true, AssemblyResolver = resolver });
        return asm.MainModule;
    }

    private static string PatchWorld(string path)
    {
        var mod = LoadModule(path);
        var terrain = mod.GetType("Biofactory.Environment.Terrain");
        var preview = mod.GetType("Biofactory.Environment.TerrainBrushPreview");
        if (terrain == null || preview == null) throw new Exception("Terrain types not found (wrong game version?)");

        var setMethod = terrain.Methods.First(m => m.Name == "SetTerrainID");
        var brushMethod = terrain.Methods.First(m => m.Name == "IsTerrainInBrush");
        var refresh = preview.Methods.First(m => m.Name == "Refresh");

        if (CountIndestructibleCalls(setMethod) == 0 && CountIndestructibleCalls(brushMethod) == 0)
            return "already patched";

        int n = PatchTerrainMethod(setMethod);
        n += PatchTerrainMethod(brushMethod);
        n += PatchPreview(mod, refresh);
        if (n < 4) throw new Exception("hard rock IL pattern not found (wrong game version?)");

        Save(mod.Assembly, path);
        return "patched";
    }

    private static int CountIndestructibleCalls(MethodDefinition m)
    {
        return m.Body.Instructions.Count(i => i.OpCode == OpCodes.Callvirt
            && i.Operand is MethodReference mr && mr.Name == "get_IsIndestructible");
    }

    private static int PatchTerrainMethod(MethodDefinition method)
    {
        int patched = 0;
        var instrs = method.Body.Instructions;
        for (int i = 0; i < instrs.Count; i++)
        {
            var call = instrs[i];
            if (call.OpCode != OpCodes.Callvirt) continue;
            if (!(call.Operand is MethodReference mr) || mr.Name != "get_IsIndestructible") continue;
            if (i + 1 >= instrs.Count || i - 1 < 0) continue;
            var br = instrs[i + 1];
            if (br.OpCode != OpCodes.Brtrue && br.OpCode != OpCodes.Brtrue_S) continue;

            instrs[i - 1].OpCode = OpCodes.Nop; instrs[i - 1].Operand = null;
            call.OpCode = OpCodes.Nop; call.Operand = null;
            br.OpCode = OpCodes.Nop; br.Operand = null;
            patched++;
            i++;
        }
        return patched;
    }

    private static void ReplaceRange(MethodDefinition method, int start, int end, List<Instruction> replacement)
    {
        var il = method.Body.GetILProcessor();
        var instrs = method.Body.Instructions;
        Instruction anchor = end + 1 < instrs.Count ? instrs[end + 1] : null;
        var old = new List<Instruction>();
        for (int i = start; i <= end; i++) old.Add(instrs[i]);
        foreach (var o in old) instrs.Remove(o);
        if (anchor != null) { foreach (var ins in replacement) il.InsertBefore(anchor, ins); }
        else { foreach (var ins in replacement) il.Append(ins); }
    }

    private static int PatchPreview(ModuleDefinition mod, MethodDefinition method)
    {
        var il = method.Body.GetILProcessor();
        var instrs = method.Body.Instructions;

        MethodReference opInequality = null, getIndestructible = null, setColor = null, colorCtor = null;
        FieldReference diggable = null, blocked = null;

        foreach (var ins in instrs)
        {
            var m = ins.Operand as MethodReference;
            if (m != null)
            {
                if (m.Name == "op_Inequality" && m.DeclaringType.Name == "Object") opInequality = m;
                if (m.Name == "get_IsIndestructible") getIndestructible = m;
                if (m.Name == "SetColor") setColor = m;
                if (ins.OpCode == OpCodes.Newobj && m.Name == ".ctor" && m.DeclaringType.Name == "Color" && m.Parameters.Count == 4)
                    colorCtor = m;
            }
            var f = ins.Operand as FieldReference;
            if (f != null)
            {
                if (f.Name == "DiggableColor") diggable = f;
                if (f.Name == "BlockedColor") blocked = f;
            }
        }
        if (colorCtor == null)
        {
            var core = mod.AssemblyReferences.FirstOrDefault(r => r.Name == "UnityEngine.CoreModule");
            if (core != null)
            {
                var colorType = new TypeReference("UnityEngine", "Color", mod, core);
                colorCtor = new MethodReference(".ctor", mod.TypeSystem.Void, colorType) { HasThis = true };
                for (int i = 0; i < 4; i++) colorCtor.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Single));
            }
        }
        if (opInequality == null || getIndestructible == null || setColor == null || diggable == null || blocked == null || colorCtor == null)
            throw new Exception("brush preview references not found (wrong game version?)");

        int start = -1, end = -1;
        for (int i = 0; i + 3 < instrs.Count; i++)
        {
            if (instrs[i].OpCode == OpCodes.Ldloc_S && instrs[i + 1].OpCode == OpCodes.Ldnull
                && instrs[i + 2].OpCode == OpCodes.Call && instrs[i + 2].Operand == opInequality)
            {
                start = i;
                for (int j = i + 3; j < instrs.Count; j++)
                    if (instrs[j].OpCode == OpCodes.Stloc_S) { end = j; break; }
                break;
            }
        }
        if (start < 0 || end < 0) throw new Exception("brush preview state pattern not found (wrong game version?)");

        var blockVar = (VariableDefinition)instrs[start].Operand;
        var numVar = (VariableDefinition)instrs[end].Operand;

        var l1 = Instruction.Create(OpCodes.Nop);
        var l2 = Instruction.Create(OpCodes.Nop);
        var l3 = Instruction.Create(OpCodes.Nop);
        ReplaceRange(method, start, end, new List<Instruction>
        {
            Instruction.Create(OpCodes.Ldloc, blockVar),
            Instruction.Create(OpCodes.Ldnull),
            Instruction.Create(OpCodes.Call, opInequality),
            Instruction.Create(OpCodes.Brtrue, l1),
            Instruction.Create(OpCodes.Ldc_I4_0),
            Instruction.Create(OpCodes.Br, l2),
            l1,
            Instruction.Create(OpCodes.Ldloc, blockVar),
            Instruction.Create(OpCodes.Callvirt, getIndestructible),
            Instruction.Create(OpCodes.Brtrue, l3),
            Instruction.Create(OpCodes.Ldc_I4_1),
            Instruction.Create(OpCodes.Br, l2),
            l3,
            Instruction.Create(OpCodes.Ldc_I4_2),
            l2,
            Instruction.Create(OpCodes.Stloc, numVar),
        });

        instrs = method.Body.Instructions;
        int cstart = -1, cend = -1;
        for (int i = 0; i + 5 < instrs.Count; i++)
        {
            if (instrs[i].OpCode == OpCodes.Ldloc_S && instrs[i + 1].OpCode == OpCodes.Ldc_I4_1
                && (instrs[i + 2].OpCode == OpCodes.Beq || instrs[i + 2].OpCode == OpCodes.Beq_S)
                && instrs[i + 3].OpCode == OpCodes.Ldsfld && instrs[i + 3].Operand == blocked)
            {
                cstart = i;
                for (int j = i + 3; j < instrs.Count; j++)
                    if (instrs[j].OpCode == OpCodes.Callvirt && instrs[j].Operand == setColor) { cend = j; break; }
                break;
            }
        }
        if (cstart < 0 || cend < 0) throw new Exception("brush preview colour pattern not found (wrong game version?)");

        var cNumVar = (VariableDefinition)instrs[cstart].Operand;
        var dig = Instruction.Create(OpCodes.Nop);
        var pur = Instruction.Create(OpCodes.Nop);
        var set = Instruction.Create(OpCodes.Nop);
        ReplaceRange(method, cstart, cend, new List<Instruction>
        {
            Instruction.Create(OpCodes.Ldloc, cNumVar),
            Instruction.Create(OpCodes.Ldc_I4_1),
            Instruction.Create(OpCodes.Beq, dig),
            Instruction.Create(OpCodes.Ldloc, cNumVar),
            Instruction.Create(OpCodes.Ldc_I4_2),
            Instruction.Create(OpCodes.Beq, pur),
            Instruction.Create(OpCodes.Ldsfld, blocked),
            Instruction.Create(OpCodes.Br, set),
            dig,
            Instruction.Create(OpCodes.Ldsfld, diggable),
            Instruction.Create(OpCodes.Br, set),
            pur,
            Instruction.Create(OpCodes.Ldc_R4, 0.65f),
            Instruction.Create(OpCodes.Ldc_R4, 0.25f),
            Instruction.Create(OpCodes.Ldc_R4, 0.95f),
            Instruction.Create(OpCodes.Ldc_R4, 0.45f),
            Instruction.Create(OpCodes.Newobj, colorCtor),
            set,
            Instruction.Create(OpCodes.Callvirt, setColor),
        });

        return 2;
    }
}
