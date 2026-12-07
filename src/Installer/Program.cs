using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Security.Principal;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Microsoft.Win32;

internal static class Program
{
    private const string GameFolder = "Biofactory Playtest";

    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("=== Biofactory QoL installer ===");
        Console.WriteLine();

        string gameDir = args.Length > 0 ? args[0] : DetectGame();
        while (gameDir == null || !Directory.Exists(gameDir))
        {
            Console.Write("Не нашёл игру. Вставь путь к папке Biofactory Playtest: ");
            gameDir = Console.ReadLine()?.Trim().Trim('"');
        }

        string managed = Path.Combine(gameDir, "Biofactory_Data", "Managed");
        string dataDll = Path.Combine(managed, "Biofactory.Data.dll");
        string toolsDll = Path.Combine(managed, "Biofactory.Tools.dll");
        string worldDll = Path.Combine(managed, "Biofactory.World.dll");

        if (!File.Exists(dataDll) || !File.Exists(toolsDll) || !File.Exists(worldDll))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("В этой папке нет Biofactory.Data.dll / Biofactory.Tools.dll / Biofactory.World.dll.");
            Console.ResetColor();
            return Pause(1);
        }

        if (!CanWrite(dataDll) && !IsAdmin())
        {
            Console.WriteLine("Нужны права администратора — запрашиваю...");
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = Environment.ProcessPath,
                    Arguments = "\"" + gameDir + "\"",
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi);
                return 0;
            }
            catch
            {
                Console.WriteLine("Не удалось получить права. Запусти установщик от имени администратора.");
                return Pause(5);
            }
        }

        Console.WriteLine("Игра: " + gameDir);
        Console.WriteLine();

        try
        {
            Backup(dataDll);
            Backup(toolsDll);
            Backup(worldDll);

            Console.WriteLine("[1/5] Патчу Biofactory.Data.dll (загрузчик мода)...");
            if (PatchData(dataDll) < 0) return Pause(2);

            Console.WriteLine("[2/5] Патчу Biofactory.Tools.dll (лимит выделения)...");
            if (PatchTools(toolsDll) < 0) return Pause(3);

            Console.WriteLine("[3/5] Патчу Biofactory.World.dll (твёрдый камень)...");
            if (PatchWorld(worldDll) < 0) return Pause(6);

            Console.WriteLine("[4/5] Ставлю TerraformToolTiers.dll...");
            Extract("TerraformToolTiers.dll", Path.Combine(managed, "TerraformToolTiers.dll"));

            Console.WriteLine("[5/5] Ставлю курсор...");
            string persistent = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "AppData", "LocalLow", "Bioreactor Studios", "Biofactory");
            Directory.CreateDirectory(persistent);
            Extract("cursor.png", Path.Combine(persistent, "cursor.png"));

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine();
            Console.WriteLine("Готово. Запускай игру через Steam.");
            Console.WriteLine("Откат: удалить TerraformToolTiers.dll и восстановить *.vanilla.bak,");
            Console.WriteLine("либо Steam -> Проверить целостность файлов игры.");
            Console.ResetColor();
            return Pause(0);
        }
        catch (Exception e)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Ошибка: " + e.Message);
            Console.ResetColor();
            return Pause(4);
        }
    }

    private static bool CanWrite(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            return true;
        }
        catch { return false; }
    }

    private static bool IsAdmin()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    private static int Pause(int code)
    {
        Console.WriteLine();
        Console.WriteLine("Нажми любую клавишу...");
        try { Console.ReadKey(true); } catch { }
        return code;
    }

    private static void Backup(string path)
    {
        string bak = path + ".vanilla.bak";
        if (!File.Exists(bak)) File.Copy(path, bak);
    }

    private static void WriteAtomic(AssemblyDefinition asm, string path)
    {
        string tmp = path + ".qol.tmp";
        asm.Write(tmp, new WriterParameters());
        File.Copy(tmp, path, true);
        File.Delete(tmp);
    }

    private static void Extract(string resourceName, string targetPath)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException("resource not found: " + resourceName);
        using var file = File.Create(targetPath);
        stream.CopyTo(file);
    }

    private static string DetectGame()
    {
        var candidates = new List<string>();
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var steamPath = key?.GetValue("SteamPath") as string;
            if (!string.IsNullOrEmpty(steamPath))
            {
                candidates.Add(Path.Combine(steamPath, "steamapps", "common", GameFolder));
                var vdf = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    foreach (var line in File.ReadAllLines(vdf))
                    {
                        int i = line.IndexOf("\"path\"", StringComparison.OrdinalIgnoreCase);
                        if (i < 0) continue;
                        var parts = line.Split('"');
                        if (parts.Length >= 4)
                            candidates.Add(Path.Combine(parts[3].Replace(@"\\", @"\"), "steamapps", "common", GameFolder));
                    }
                }
            }
        }
        catch { }

        foreach (var drive in new[] { "C", "D", "E", "F" })
        {
            candidates.Add($@"{drive}:\Program Files (x86)\Steam\steamapps\common\{GameFolder}");
            candidates.Add($@"{drive}:\SteamLibrary\steamapps\common\{GameFolder}");
            candidates.Add($@"{drive}:\Steam\steamapps\common\{GameFolder}");
            candidates.Add($@"{drive}:\Games\Steam\steamapps\common\{GameFolder}");
        }

        foreach (var c in candidates.Distinct())
            if (File.Exists(Path.Combine(c, "Biofactory.exe"))) return c;
        return null;
    }

    private static ModuleDefinition Load(string path)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true, AssemblyResolver = resolver });
        return asm.MainModule;
    }

    // ---------- Biofactory.Data.dll : inject mod loader ----------

    private static int PatchData(string path)
    {
        var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true });
        var mod = asm.MainModule;

        if (mod.Types.Any(t => t.Methods.Any(m => m.HasBody &&
                m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldstr && (i.Operand as string) == "TerraformToolTiers.Bootstrap"))))
        {
            Console.WriteLine("      уже пропатчено, пропускаю");
            return 0;
        }

        var type = mod.GetType("DataRegistryManager");
        var awake = type?.Methods.FirstOrDefault(m => m.Name == "Awake" && m.HasBody);
        if (awake == null) { Console.Error.WriteLine("      не нашёл DataRegistryManager.Awake"); return -1; }

        var body = awake.Body;
        var il = body.GetILProcessor();
        var first = body.Instructions[0];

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

        WriteAtomic(asm, path);
        Console.WriteLine("      ок");
        return 0;
    }

    // ---------- Biofactory.Tools.dll : selection limit ----------

    private static int PatchTools(string path)
    {
        var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true });
        var mod = asm.MainModule;
        var type = mod.GetType("Biofactory.Tools.CopyToolSystem");
        var method = type?.Methods.FirstOrDefault(m => m.Name == "UpdateSelecting" && m.HasBody);
        if (method == null) { Console.Error.WriteLine("      не нашёл CopyToolSystem.UpdateSelecting"); return -1; }

        if (method.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldc_I4 && i.Operand is int v && v == 255))
        {
            Console.WriteLine("      уже пропатчено, пропускаю");
            return 0;
        }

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
        if (patched == 0) { Console.Error.WriteLine("      не нашёл константу лимита (другая версия игры?)"); return -1; }

        WriteAtomic(asm, path);
        Console.WriteLine("      ок");
        return 0;
    }

    // ---------- Biofactory.World.dll : hard rock terraform ----------

    private static int PatchWorld(string path)
    {
        var mod = Load(path);
        var terrain = mod.GetType("Biofactory.Environment.Terrain");
        var preview = mod.GetType("Biofactory.Environment.TerrainBrushPreview");
        if (terrain == null || preview == null) { Console.Error.WriteLine("      не нашёл Terrain/TerrainBrushPreview"); return -1; }

        var setMethod = terrain.Methods.First(m => m.Name == "SetTerrainID");
        var brushMethod = terrain.Methods.First(m => m.Name == "IsTerrainInBrush");
        if (IsWorldPatched(setMethod))
        {
            Console.WriteLine("      уже пропатчено, пропускаю");
            return 0;
        }

        int n = PatchTerrainMethod(setMethod);
        n += PatchTerrainMethod(brushMethod);
        n += PatchPreview(mod, preview.Methods.First(m => m.Name == "Refresh"));
        if (n < 4) { Console.Error.WriteLine("      не совпал шаблон IL (другая версия игры?)"); return -1; }

        WriteAtomic(mod.Assembly, path);
        Console.WriteLine("      ок");
        return 0;
    }

    private static bool IsWorldPatched(MethodDefinition m)
    {
        // after patching the IsIndestructible call in these methods is replaced with nops
        int calls = m.Body.Instructions.Count(i => i.OpCode == OpCodes.Callvirt
            && i.Operand is MethodReference mr && mr.Name == "get_IsIndestructible");
        return calls == 0 && m.Body.Instructions.Any(i => i.OpCode == OpCodes.Nop && m.Body.Instructions.Count > 0);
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
            Console.Error.WriteLine("      не нашёл ссылки для подсветки кисти");
            return -1;
        }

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
        if (start < 0 || end < 0) { Console.Error.WriteLine("      не нашёл расчёт состояния кисти"); return -1; }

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
        if (cstart < 0 || cend < 0) { Console.Error.WriteLine("      не нашёл выбор цвета кисти"); return -1; }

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
