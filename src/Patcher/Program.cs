using System;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("usage: Patcher <in dll> <out dll> [modDllRelativePath]");
            return 1;
        }

        string input = args[0];
        string output = args[1];
        string modRel = args.Length > 2 ? args[2] : "\\Biofactory_Data\\Managed\\TerraformToolTiers.dll";

        var asm = AssemblyDefinition.ReadAssembly(input, new ReaderParameters { InMemory = true });
        var mod = asm.MainModule;

        var type = mod.GetType("DataRegistryManager");
        if (type == null) { Console.WriteLine("DataRegistryManager not found"); return 2; }
        var awake = type.Methods.FirstOrDefault(m => m.Name == "Awake" && m.HasBody);
        if (awake == null) { Console.WriteLine("Awake not found"); return 3; }

        var body = awake.Body;
        var il = body.GetILProcessor();
        var originalFirst = body.Instructions[0];

        // IMPORTANT: build every reference against the target module's OWN core library
        // (mscorlib), never against the .NET runtime this patcher runs on.
        var corlib = mod.TypeSystem.CoreLibrary;
        TypeReference Ref(string ns, string name) => new TypeReference(ns, name, mod, corlib);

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

        var coreRef = mod.AssemblyReferences.FirstOrDefault(r => r.Name == "UnityEngine.CoreModule")
                      ?? mod.AssemblyReferences.FirstOrDefault(r => r.Name == "UnityEngine");
        if (coreRef == null) { Console.WriteLine("UnityEngine reference not found"); return 4; }
        var debugType = new TypeReference("UnityEngine", "Debug", mod, coreRef);
        var mLog = new MethodReference("Log", mod.TypeSystem.Void, debugType) { HasThis = false };
        mLog.Parameters.Add(new ParameterDefinition(mod.TypeSystem.Object));

        var tryInstrs = new[]
        {
            il.Create(OpCodes.Call, mCurrentDomain),
            il.Create(OpCodes.Callvirt, mBaseDir),
            il.Create(OpCodes.Ldstr, modRel),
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
            il.Create(OpCodes.Leave, originalFirst),
            il.Create(OpCodes.Nop),
        };

        // catch: log via UnityEngine.Debug.Log (string, not exception) and continue
        var exVar = new VariableDefinition(exceptionType);
        body.Variables.Add(exVar);
        var handlerStloc = il.Create(OpCodes.Stloc, exVar);
        var handlerLdstr = il.Create(OpCodes.Ldstr, "[TerraformTiers] loader failed: ");
        var handlerLdloc = il.Create(OpCodes.Ldloc, exVar);
        var handlerToString = il.Create(OpCodes.Callvirt, mToString);
        var handlerConcat = il.Create(OpCodes.Call, mConcat);
        var handlerLog = il.Create(OpCodes.Call, mLog);
        var handlerLeave = il.Create(OpCodes.Leave, originalFirst);

        foreach (var ins in tryInstrs) il.InsertBefore(originalFirst, ins);
        il.InsertBefore(originalFirst, handlerStloc);
        il.InsertBefore(originalFirst, handlerLdstr);
        il.InsertBefore(originalFirst, handlerLdloc);
        il.InsertBefore(originalFirst, handlerToString);
        il.InsertBefore(originalFirst, handlerConcat);
        il.InsertBefore(originalFirst, handlerLog);
        il.InsertBefore(originalFirst, handlerLeave);

        body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
        {
            TryStart = tryInstrs[0],
            TryEnd = tryInstrs[tryInstrs.Length - 1],
            HandlerStart = handlerStloc,
            HandlerEnd = originalFirst,
            CatchType = exceptionType,
        });

        asm.Write(output, new WriterParameters());
        Console.WriteLine("patched -> " + output);
        Console.WriteLine("core library: " + corlib);
        return 0;
    }
}



