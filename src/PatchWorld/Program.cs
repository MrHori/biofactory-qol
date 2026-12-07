using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 2) { Console.WriteLine("usage: PatchWorld <in> <out>"); return 1; }
        string input = args[0], output = args[1];

        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(input)));
        var asm = AssemblyDefinition.ReadAssembly(input, new ReaderParameters { InMemory = true, AssemblyResolver = resolver });
        var mod = asm.MainModule;

        var terrain = mod.GetType("Biofactory.Environment.Terrain");
        var preview = mod.GetType("Biofactory.Environment.TerrainBrushPreview");
        if (terrain == null || preview == null) { Console.WriteLine("types not found"); return 2; }

        int changes = 0;
        changes += PatchTerrainMethod(terrain.Methods.First(m => m.Name == "SetTerrainID"));
        changes += PatchTerrainMethod(terrain.Methods.First(m => m.Name == "IsTerrainInBrush"));
        changes += PatchPreview(mod, preview.Methods.First(m => m.Name == "Refresh"));

        asm.Write(output, new WriterParameters());
        Console.WriteLine("changes: " + changes);
        return 0;
    }

    // drop "!block.IsIndestructible" guard (ldloc / callvirt / brtrue -> nop)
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

        if (anchor != null)
        {
            foreach (var ins in replacement) il.InsertBefore(anchor, ins);
        }
        else
        {
            foreach (var ins in replacement) il.Append(ins);
        }
    }

    private static int PatchPreview(ModuleDefinition mod, MethodDefinition method)
    {
        var il = method.Body.GetILProcessor();
        var instrs = method.Body.Instructions;

        MethodReference opInequality = null, getIndestructible = null, setColor = null, colorCtor = null;
        FieldReference diggable = null, blocked = null;

        foreach (var ins in instrs)
        {
            if (ins.Operand is MethodReference m)
            {
                if (m.Name == "op_Inequality" && m.DeclaringType.Name == "Object") opInequality = m;
                if (m.Name == "get_IsIndestructible") getIndestructible = m;
                if (m.Name == "SetColor") setColor = m;
                if (ins.OpCode == OpCodes.Newobj && m.Name == ".ctor" && m.DeclaringType.Name == "Color" && m.Parameters.Count == 4)
                    colorCtor = m;
            }
            if (ins.Operand is FieldReference f)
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
        {
            Console.WriteLine("preview refs missing");
            return -1;
        }

        // ---- part 1: num = block == null ? 0 : (indestructible ? 2 : 1) ----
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
        if (start < 0 || end < 0) { Console.WriteLine("num pattern not found"); return -1; }

        var blockVar = (VariableDefinition)instrs[start].Operand;
        var numVar = (VariableDefinition)instrs[end].Operand;

        var l1 = Instruction.Create(OpCodes.Nop);
        var l2 = Instruction.Create(OpCodes.Nop);
        var l3 = Instruction.Create(OpCodes.Nop);
        var seq = new List<Instruction>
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
        };
        ReplaceRange(method, start, end, seq);

        // ---- part 2: colours ----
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
        if (cstart < 0 || cend < 0) { Console.WriteLine("colour pattern not found"); return -1; }

        var cNumVar = (VariableDefinition)instrs[cstart].Operand;
        var dig = Instruction.Create(OpCodes.Nop);
        var pur = Instruction.Create(OpCodes.Nop);
        var set = Instruction.Create(OpCodes.Nop);
        var cSeq = new List<Instruction>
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
        };
        ReplaceRange(method, cstart, cend, cSeq);

        return 2;
    }
}
