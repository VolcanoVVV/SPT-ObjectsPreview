using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using HarmonyLib;
using HarmonyLib.Tools;

// HarmonyX in this game targets the .NET Framework/Mono runtime. Run its logging
// positive control here instead of initializing AccessTools inside PowerShell Core.
internal static class ArtilleryWarningRegression
{
    private static string gamePath;
    private static int messages;

    private static int Main(string[] args)
    {
        try
        {
            gamePath = args[0];
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
            Run(args[1]);
            Console.WriteLine("PASS: old artillery property probe warns; 1000 fixed probes emit zero Harmony messages.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    private static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        string file = new AssemblyName(args.Name).Name + ".dll";
        foreach (string folder in new[] { "BepInEx/core", "EscapeFromTarkov_Data/Managed" })
        {
            string path = Path.Combine(gamePath, folder, file);
            if (File.Exists(path)) return Assembly.LoadFrom(path);
        }
        return null;
    }

    private static void Run(string pluginPath)
    {
        Assembly game = Assembly.LoadFrom(Path.Combine(gamePath, "EscapeFromTarkov_Data/Managed/Assembly-CSharp.dll"));
        Type zoneType = game.GetType("CommonAssets.Scripts.ArtilleryShelling.ArtilleryShellingZone", true);
        Logger.MessageReceived += OnMessage;
        Logger.ChannelFilter = Logger.LogChannel.All;
        AccessTools.Property(zoneType, "Center");
        if (messages == 0) throw new Exception("Positive control did not emit a Harmony warning.");
        messages = 0;
        object zone = FormatterServices.GetUninitializedObject(zoneType);
        MethodInfo read = Assembly.LoadFrom(pluginPath).GetType("ObjectsPreview.Integrations.ArtilleryAreaProvider", true)
            .GetMethod("ReadMember", BindingFlags.Static | BindingFlags.NonPublic);
        foreach (string name in new[] { "Center", "GridStep", "Points", "Rotate", "UsedInPlanedShelling" })
        {
            object actual = read.Invoke(null, new object[] { zone, name });
            object expected = zoneType.GetField(name).GetValue(zone);
            if (!Object.Equals(actual, expected)) throw new Exception("Wrong field value: " + name);
        }
        for (int i = 0; i < 500; i++)
        {
            read.Invoke(null, new object[] { zone, "Center" });
            if (read.Invoke(null, new object[] { zone, "OptionalUnknownMember" }) != null)
                throw new Exception("Unknown member must return null.");
        }
        if (messages != 0) throw new Exception("Fixed probes still emit Harmony messages.");
        Logger.MessageReceived -= OnMessage;
    }

    private static void OnMessage(object sender, Logger.LogEventArgs args) { messages++; }
}
