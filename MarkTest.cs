using System;
using System.Globalization;
using System.Threading;
using Runebook;

static class MarkTest
{
    static void Check(bool ok, string what) { if (!ok) { Console.WriteLine("HATA: " + what); Environment.Exit(1); } }

    static void Main()
    {
        Thread.CurrentThread.CurrentCulture = new CultureInfo("tr-TR"); // ondalık virgül kaydı bozmamalı
        var a = new Mark { World = -5, X = 1.5f, Y = 30.25f, Z = -9999.125f, Yaw = 270.5f, Name = "Ev | Çiftlik\nüst" };
        var b = new Mark { World = 7, Name = "" };
        var all = Mark.LoadAll(Mark.SaveAll(new[] { a, b }));
        Check(all.Count == 2, "adet");
        Check(all[0].World == -5 && all[0].X == 1.5f && all[0].Y == 30.25f && all[0].Z == -9999.125f && all[0].Yaw == 270.5f, "konum");
        Check(all[0].Name == "Ev | Çiftlik üst" && all[1].Name == "", "isim");
        Check(Mark.LoadAll(null).Count == 0 && Mark.LoadAll("").Count == 0 && Mark.Load("bozuk|1|2") == null, "bozuk veri");
        Console.WriteLine("Mark testi tamam");
    }
}
