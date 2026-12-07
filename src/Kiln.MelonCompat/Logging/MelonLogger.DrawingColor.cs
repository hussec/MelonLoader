using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using Kiln.MelonCompat;
using MelonLoader.Logging;
using DrawingColor = System.Drawing.Color;

namespace MelonLoader;

// MelonLoader 0.6 took System.Drawing.Color where 0.7 takes ColorARGB. Mods built against 0.6 still
// call these overloads, so they are kept here even though the 0.7.4 API no longer has them.
public partial class MelonLogger
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(DrawingColor txt_color, object obj) => LogBridge.Message(Assembly.GetCallingAssembly(), Convert(txt_color), LogBridge.Text(obj));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(DrawingColor txt_color, string txt) => LogBridge.Message(Assembly.GetCallingAssembly(), Convert(txt_color), txt);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Msg(DrawingColor txt_color, string txt, params object[] args) => LogBridge.Message(Assembly.GetCallingAssembly(), Convert(txt_color), string.Format(txt, args));

    private static ColorARGB Convert(DrawingColor colour) => ColorARGB.FromArgb(colour.A, colour.R, colour.G, colour.B);

    public partial class Instance
    {
        public Instance(string name, DrawingColor color) : this(name, Convert(color)) { }

        public void Msg(DrawingColor txt_color, object obj) => LogBridge.Message(_logger, Convert(txt_color), LogBridge.Text(obj));
        public void Msg(DrawingColor txt_color, string txt) => LogBridge.Message(_logger, Convert(txt_color), txt);
        public void Msg(DrawingColor txt_color, string txt, params object[] args) => LogBridge.Message(_logger, Convert(txt_color), string.Format(txt, args));
    }
}
