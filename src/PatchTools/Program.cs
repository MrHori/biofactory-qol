using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("usage: PatchTools <in dll> <out dll> [newLimit]");
            return 1;
        }

        string input = args[0];
        string output = args[1];
        int newLimit = args.Length > 2 ? int.Parse(args[2]) : 255;

        var asm = AssemblyDefinition.ReadAssembly(input, new ReaderParameters { InMemory = true });
        var mod = asm.MainModule;

        var type = mod.GetType("Biofactory.Tools.CopyToolSystem");
        if (type == null) { Console.WriteLine("CopyToolSystem not found"); return 2; }

        var method = type.Methods.FirstOrDefault(m => m.Name == "UpdateSelecting" && m.HasBody);
        if (method == null) { Console.WriteLine("UpdateSelecting not found"); return 3; }

        int patched = 0;
        foreach (var ins in method.Body.Instructions)
        {
            if (ins.OpCode == OpCodes.Ldc_I4_S && (sbyte)ins.Operand == 31)
            {
                ins.OpCode = OpCodes.Ldc_I4;
                ins.Operand = newLimit;
                patched++;
            }
            else if (ins.OpCode == OpCodes.Ldc_I4 && ins.Operand is int v && v == 31)
            {
                ins.Operand = newLimit;
                patched++;
            }
        }

        if (patched == 0) { Console.WriteLine("limit constant 31 not found in UpdateSelecting"); return 4; }

        asm.Write(output, new WriterParameters());
        Console.WriteLine($"patched {patched} instruction(s) -> {output}, new limit {newLimit}");
        return 0;
    }
}
