// GWC · Grand Wheel Control — made by Lavarey
// Volante Thrustmaster T150 para GTA V Legacy (solo modo historia).
//
// No modifica la memoria del juego: lee el volante con Windows (winmm), manda los controles con
// funciones del propio juego y mueve la fuerza del volante (force feedback) con DirectInput.
//
// Instalar: este archivo y la carpeta "GWC" van dentro de la carpeta "scripts" del juego.
// Menú: botón PS del volante (13) o la tecla F10.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GTA;
using GTA.Native;
using GTA.UI;
using Keys = System.Windows.Forms.Keys;
using KeyEventArgs = System.Windows.Forms.KeyEventArgs;
using DFont = System.Drawing.Font;

namespace GwcMod
{
    // =====================================================================================
    //  Funciones del juego (por número, para que no dependan de la versión del cargador)
    // =====================================================================================
    internal static class N
    {
        public const ulong DRAW_RECT = 0x3A618A217E5154F0UL;
        public const ulong SET_TEXT_FONT = 0x66E0276CC5F6B9DAUL;
        public const ulong SET_TEXT_SCALE = 0x07C837F9A01C34C9UL;
        public const ulong SET_TEXT_COLOUR = 0xBE6B23FFA53FB442UL;
        public const ulong SET_TEXT_JUSTIFICATION = 0x4E096588B13FFECAUL;
        public const ulong SET_TEXT_WRAP = 0x63145D9C883A1A70UL;
        public const ulong BEGIN_TEXT_COMMAND_DISPLAY_TEXT = 0x25FBB336DF1804CBUL;
        public const ulong END_TEXT_COMMAND_DISPLAY_TEXT = 0xCD015E5BB0D96A57UL;
        public const ulong ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME = 0x6C188BE134E074AAUL;
        public const ulong BEGIN_TEXT_COMMAND_THEFEED_POST = 0x202709F4C58A0424UL;
        public const ulong END_TEXT_COMMAND_THEFEED_POST_TICKER = 0x2ED7843F8F801023UL;
        public const ulong SET_CONTROL_VALUE_NEXT_FRAME = 0xE8A25867FBA3B05EUL;
        public const ulong DISABLE_CONTROL_ACTION = 0xFE99B66D079CF6BCUL;
        public const ulong DISABLE_ALL_CONTROL_ACTIONS = 0x5F4B6931816E599BUL;
        public const ulong GET_IS_LOADING_SCREEN_ACTIVE = 0x10D0A8F259E93EC9UL;
        public const ulong IS_SCREEN_FADED_OUT = 0xB16FCE9DDC7BA182UL;
        public const ulong HIDE_HUD_AND_RADAR_THIS_FRAME = 0x719FF505F097FD20UL;
        public const ulong GET_ASPECT_RATIO = 0xF1307EF624A80D87UL;
        public const ulong SET_VEHICLE_INDICATOR_LIGHTS = 0xB5D45264751B7DF0UL;
        public const ulong SET_SCRIPT_GFX_DRAW_ORDER = 0x61BB1D9B3A95D802UL;
        public const ulong PLAY_SOUND_FRONTEND = 0x67C540AA08E4A6F5UL;

        public static void Call(ulong native, params InputArgument[] args)
        {
            Function.Call((Hash)native, args);
        }

        public static T Get<T>(ulong native, params InputArgument[] args)
        {
            return Function.Call<T>((Hash)native, args);
        }

        // El juego admite trozos de menos de 100 bytes: se parte el texto por los espacios.
        public static void PushText(string text)
        {
            int start = 0;
            while (start < text.Length)
            {
                int bytes = 0, i = start, space = -1;
                while (i < text.Length)
                {
                    char c = text[i];
                    int size = c < 0x80 ? 1 : (c < 0x800 ? 2 : 3);
                    if (bytes + size > 90) break;
                    bytes += size;
                    if (c == ' ') space = i;
                    i++;
                }
                int end = i >= text.Length ? text.Length : (space > start ? space + 1 : i);
                Call(ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text.Substring(start, end - start));
                start = end;
            }
        }
    }

    internal static class Log
    {
        static string path;

        public static void Start(string file)
        {
            path = file;
            try { File.WriteAllText(file, "", Encoding.UTF8); }
            catch { path = null; }
        }

        public static void Write(string message)
        {
            if (path == null) return;
            try { File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + message + "\r\n", Encoding.UTF8); }
            catch { }
        }
    }

    internal static class Num
    {
        public static float Clamp(float value, float min, float max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        public static float Clamp01(float value)
        {
            return Clamp(value, 0f, 1f);
        }
    }

    // =====================================================================================
    //  Errores y avisos
    // =====================================================================================
    internal sealed class Problem
    {
        public string Key;
        public bool Serious;
        public string Text;
    }

    internal sealed class Problems
    {
        public readonly List<Problem> List = new List<Problem>();
        public int Version;

        public void Set(string key, bool serious, string text)
        {
            foreach (Problem p in List)
            {
                if (p.Key != key) continue;
                if (p.Text == text && p.Serious == serious) return;
                p.Text = text;
                p.Serious = serious;
                Version++;
                Log.Write((serious ? "ERROR " : "AVISO ") + key + ": " + text);
                return;
            }
            Problem added = new Problem();
            added.Key = key;
            added.Serious = serious;
            added.Text = text;
            List.Add(added);
            Version++;
            Log.Write((serious ? "ERROR " : "AVISO ") + key + ": " + text);
        }

        public void Clear(string key)
        {
            for (int i = List.Count - 1; i >= 0; i--)
            {
                if (List[i].Key != key) continue;
                List.RemoveAt(i);
                Version++;
                Log.Write("Resuelto: " + key);
            }
        }
    }

    // =====================================================================================
    //  Ajustes (se guardan en scripts\GWC\GWC.ini)
    // =====================================================================================
    internal sealed class Config
    {
        // Dirección
        public int Estilo = 1;              // 0 arcade, 1 equilibrado, 2 simulador, 3 personalizado
        public float GiroTope = 120f;       // grados hacia cada lado para girar a tope
        public int RotacionPanel = 900;     // grados puestos en el panel de Thrustmaster
        public float Curva = 1.1f;
        public float ZonaCentro = 0.5f;     // %
        public float ZonaJuego = 10f;       // % (compensa la zona muerta de GTA)
        public float MenosGiroRapido = 20f; // %
        public float Suavizado = 0f;        // %
        public float GiroMoto = 100f;       // %
        public bool InvertirVolante = false;
        public float Centro = 32767.5f;
        // Pedales (valor en reposo y a fondo, tal como los da Windows)
        public float AcelReposo = 65535f;
        public float AcelFondo = 0f;
        public float AcelZona = 3f;
        public float AcelTope = 95f;
        public float AcelCurva = 1f;
        public float FrenoReposo = 65535f;
        public float FrenoFondo = 0f;
        public float FrenoZona = 3f;
        public float FrenoTope = 90f;
        public float FrenoCurva = 1f;
        // Fuerza
        public bool Fuerza = true;
        public float FuerzaGeneral = 70f;
        public float Centrado = 70f;
        public float CentradoParado = 15f;
        public float VelocidadFuerza = 90f; // km/h
        public float Amortiguacion = 20f;
        public float PesoParado = 40f;
        public float Golpes = 60f;
        // Botones (1-32; 101-104 = cruceta arriba, derecha, abajo, izquierda; 0 = sin asignar)
        public int BotonMenu = 13;
        public int BotonFrenoMano = 0;
        public int BotonClaxon = 0;
        public int BotonCamara = 0;
        public int BotonSalir = 0;
        public int BotonRadioSig = 0;
        public int BotonRadioAnt = 0;
        public int BotonAtras = 0;
        public int BotonFaros = 0;
        public int BotonIntIzq = 0;
        public int BotonIntDer = 0;
        // Pantalla
        public bool PantallaInicio = true;
        public float DuracionInicio = 6f;
        public bool Datos = false;
        public bool Avisos = true;
        // Avanzado (ejes: 0=X 1=Y 2=Z 3=R 4=U 5=V)
        public int EjeVolante = 0;
        public int EjeAcelerador = 3;
        public int EjeFreno = 1;
        public bool SoloConductor = true;

        public void ApplyStyle(int style)
        {
            Estilo = style;
            if (style == 0) Style(90f, 1.25f, 35f, 60f, 10f, 25f, 15f);
            else if (style == 1) Style(120f, 1.1f, 20f, 70f, 15f, 40f, 20f);
            else if (style == 2) Style(270f, 1.0f, 0f, 80f, 10f, 55f, 25f);
        }

        void Style(float lockAngle, float curve, float lessAtSpeed, float center, float centerStill, float weight, float damping)
        {
            GiroTope = lockAngle;
            Curva = curve;
            MenosGiroRapido = lessAtSpeed;
            Centrado = center;
            CentradoParado = centerStill;
            PesoParado = weight;
            Amortiguacion = damping;
        }

        static int Button(int code, int fallback)
        {
            return code == 0 || (code >= 1 && code <= 32) || (code >= 101 && code <= 104) ? code : fallback;
        }

        public void Sanitize()
        {
            Estilo = (int)Num.Clamp(Estilo, 0, 3);
            GiroTope = Num.Clamp(GiroTope, 45f, 450f);
            RotacionPanel = (int)Num.Clamp(RotacionPanel, 180, 1080);
            Curva = Num.Clamp(Curva, 0.5f, 3f);
            ZonaCentro = Num.Clamp(ZonaCentro, 0f, 15f);
            ZonaJuego = Num.Clamp(ZonaJuego, 0f, 30f);
            MenosGiroRapido = Num.Clamp(MenosGiroRapido, 0f, 80f);
            Suavizado = Num.Clamp(Suavizado, 0f, 90f);
            GiroMoto = Num.Clamp(GiroMoto, 50f, 200f);
            Centro = Num.Clamp(Centro, 0f, 65535f);
            AcelReposo = Num.Clamp(AcelReposo, 0f, 65535f);
            AcelFondo = Num.Clamp(AcelFondo, 0f, 65535f);
            AcelZona = Num.Clamp(AcelZona, 0f, 40f);
            AcelTope = Num.Clamp(AcelTope, 40f, 100f);
            AcelCurva = Num.Clamp(AcelCurva, 0.5f, 3f);
            FrenoReposo = Num.Clamp(FrenoReposo, 0f, 65535f);
            FrenoFondo = Num.Clamp(FrenoFondo, 0f, 65535f);
            FrenoZona = Num.Clamp(FrenoZona, 0f, 40f);
            FrenoTope = Num.Clamp(FrenoTope, 40f, 100f);
            FrenoCurva = Num.Clamp(FrenoCurva, 0.5f, 3f);
            FuerzaGeneral = Num.Clamp(FuerzaGeneral, 0f, 100f);
            Centrado = Num.Clamp(Centrado, 0f, 100f);
            CentradoParado = Num.Clamp(CentradoParado, 0f, 100f);
            VelocidadFuerza = Num.Clamp(VelocidadFuerza, 20f, 250f);
            Amortiguacion = Num.Clamp(Amortiguacion, 0f, 100f);
            PesoParado = Num.Clamp(PesoParado, 0f, 100f);
            Golpes = Num.Clamp(Golpes, 0f, 100f);
            BotonMenu = Button(BotonMenu, 13);
            if (BotonMenu == 0 || BotonMenu > 100) BotonMenu = 13; // la cruceta es para moverse
            BotonFrenoMano = Button(BotonFrenoMano, 0);
            BotonClaxon = Button(BotonClaxon, 0);
            BotonCamara = Button(BotonCamara, 0);
            BotonSalir = Button(BotonSalir, 0);
            BotonRadioSig = Button(BotonRadioSig, 0);
            BotonRadioAnt = Button(BotonRadioAnt, 0);
            BotonAtras = Button(BotonAtras, 0);
            BotonFaros = Button(BotonFaros, 0);
            BotonIntIzq = Button(BotonIntIzq, 0);
            BotonIntDer = Button(BotonIntDer, 0);
            DuracionInicio = Num.Clamp(DuracionInicio, 3f, 20f);
            EjeVolante = (int)Num.Clamp(EjeVolante, 0, 5);
            EjeAcelerador = (int)Num.Clamp(EjeAcelerador, 0, 5);
            EjeFreno = (int)Num.Clamp(EjeFreno, 0, 5);
        }

        bool Parse(FieldInfo field, string value)
        {
            if (field.FieldType == typeof(float))
            {
                float f;
                if (!float.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return false;
                if (float.IsNaN(f) || float.IsInfinity(f)) return false;
                field.SetValue(this, f);
                return true;
            }
            if (field.FieldType == typeof(int))
            {
                int i;
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) return false;
                field.SetValue(this, i);
                return true;
            }
            string v = value.ToLowerInvariant();
            if (v == "true" || v == "1" || v == "si" || v == "sí") { field.SetValue(this, true); return true; }
            if (v == "false" || v == "0" || v == "no") { field.SetValue(this, false); return true; }
            return false;
        }

        public static Config Load(string file, Problems problems)
        {
            Config config = new Config();
            try
            {
                if (File.Exists(file))
                {
                    List<string> bad = new List<string>();
                    foreach (string raw in File.ReadAllLines(file, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
                        int eq = line.IndexOf('=');
                        if (eq < 1) { bad.Add(line); continue; }
                        string key = line.Substring(0, eq).Trim();
                        FieldInfo field = typeof(Config).GetField(key, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                        if (field == null) continue;
                        if (!config.Parse(field, line.Substring(eq + 1).Trim())) bad.Add(key);
                    }
                    if (bad.Count > 0)
                        problems.Set("ini", false, "GWC.ini tiene valores que no entiendo (" + string.Join(", ", bad.ToArray()) + "): uso los de fábrica.");
                }
            }
            catch (Exception ex)
            {
                problems.Set("ini", false, "No he podido leer GWC.ini (" + ex.Message + "): uso los ajustes de fábrica.");
            }
            config.Sanitize();
            return config;
        }

        public void Save(string file)
        {
            try
            {
                StringBuilder text = new StringBuilder();
                text.AppendLine("; GWC - ajustes. Se cambian desde el menú del juego (botón PS o F10).");
                foreach (FieldInfo field in typeof(Config).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    text.AppendLine(field.Name + "=" + Convert.ToString(field.GetValue(this), CultureInfo.InvariantCulture));
                File.WriteAllText(file, text.ToString(), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Log.Write("No se pudo guardar GWC.ini: " + ex.Message);
            }
        }
    }

    // =====================================================================================
    //  Lectura del volante (winmm)
    // =====================================================================================
    internal struct WheelState
    {
        public uint X, Y, Z, R, U, V;
        public uint Buttons;
        public uint Pov;

        public uint Axis(int index)
        {
            switch (index)
            {
                case 0: return X;
                case 1: return Y;
                case 2: return Z;
                case 3: return R;
                case 4: return U;
                default: return V;
            }
        }

        // -1 suelta, 0 arriba, 1 derecha, 2 abajo, 3 izquierda
        public int PovDirection
        {
            get { return Pov > 35999 ? -1 : (int)(((Pov + 4500) / 9000) % 4); }
        }

        public bool Held(int code)
        {
            if (code >= 1 && code <= 32) return (Buttons & (1u << (code - 1))) != 0;
            if (code >= 101 && code <= 104) return PovDirection == code - 101;
            return false;
        }

        public static WheelState Empty()
        {
            WheelState state = new WheelState();
            state.Pov = 65535;
            return state;
        }
    }

    internal sealed class Wheel
    {
        public const int ThrustmasterVendor = 0x044F;

        [StructLayout(LayoutKind.Sequential)]
        struct JOYINFOEX
        {
            public uint size, flags, x, y, z, r, u, v, buttons, buttonNumber, pov, r1, r2;
        }

        [DllImport("winmm.dll")]
        static extern uint joyGetPosEx(uint id, ref JOYINFOEX info);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern uint joyGetDevCapsW(UIntPtr id, byte[] caps, uint size);

        int id = -1;
        long nextSearch;
        bool hasPov = true;
        public int ButtonCount;
        public int AxisCount;

        static bool Query(int index, out JOYINFOEX info)
        {
            info = new JOYINFOEX();
            info.size = (uint)Marshal.SizeOf(typeof(JOYINFOEX));
            info.flags = 0xFF; // todos los ejes, cruceta y botones
            return joyGetPosEx((uint)index, ref info) == 0;
        }

        // Busca un mando de Thrustmaster (fabricante 044F) que esté conectado.
        void Find()
        {
            byte[] caps = new byte[728];
            int bestAxes = -1;
            for (int i = 0; i < 16; i++)
            {
                if (joyGetDevCapsW((UIntPtr)(uint)i, caps, (uint)caps.Length) != 0) continue;
                if (BitConverter.ToUInt16(caps, 0) != ThrustmasterVendor) continue;
                JOYINFOEX probe;
                if (!Query(i, out probe)) continue;
                int axes = BitConverter.ToInt32(caps, 136);
                if (axes <= bestAxes) continue;
                bestAxes = axes;
                id = i;
                AxisCount = axes;
                ButtonCount = BitConverter.ToInt32(caps, 92);
                hasPov = (BitConverter.ToInt32(caps, 128) & 0x10) != 0;
            }
        }

        public bool Read(long now, out WheelState state)
        {
            state = WheelState.Empty();
            if (id < 0)
            {
                if (now < nextSearch) return false;
                nextSearch = now + 2000;
                Find();
                if (id < 0) return false;
            }
            JOYINFOEX info;
            if (!Query(id, out info))
            {
                id = -1;
                nextSearch = now + 1000;
                return false;
            }
            state.X = info.x;
            state.Y = info.y;
            state.Z = info.z;
            state.R = info.r;
            state.U = info.u;
            state.V = info.v;
            state.Buttons = info.buttons;
            state.Pov = hasPov ? info.pov : 65535u;
            return true;
        }
    }

    // =====================================================================================
    //  Fuerza del volante (DirectInput, llamando directamente a las interfaces COM)
    // =====================================================================================
    internal sealed class ForceFeedback
    {
        const uint DIRECTINPUT_VERSION = 0x0800;
        const uint DI8DEVCLASS_GAMECTRL = 4;
        const uint DIEDFL_ATTACHEDONLY = 0x1, DIEDFL_FORCEFEEDBACK = 0x100;
        const uint DISCL_EXCLUSIVE = 0x1, DISCL_BACKGROUND = 0x8;
        const uint DIDF_ABSAXIS = 0x1;
        const uint DIDFT_AXIS = 0x3, DIDFT_ANYINSTANCE = 0x00FFFF00;
        const int DIPROP_AUTOCENTER = 9;
        const uint DISFFC_RESET = 0x1, DISFFC_STOPALL = 0x2, DISFFC_SETACTUATORSON = 0x10;
        const uint DIEFF_OBJECTOFFSETS = 0x2, DIEFF_CARTESIAN = 0x10;
        const uint DIEP_DURATION = 0x1, DIEP_TYPESPECIFICPARAMS = 0x100, DIEP_START = 0x20000000;
        const uint DIEB_NOTRIGGER = 0xFFFFFFFF, INFINITE = 0xFFFFFFFF;

        static readonly Guid IID_IDirectInput8W = new Guid("BF798031-483A-4DA2-AA99-5D64ED369700");
        static readonly Guid GUID_XAxis = new Guid("A36D02E0-C9F3-11CF-BFC7-444553540000");
        static readonly Guid GUID_Sine = new Guid("13541C23-8E33-11D0-9AD0-00A0C9A06E35");
        static readonly Guid GUID_Spring = new Guid("13541C27-8E33-11D0-9AD0-00A0C9A06E35");
        static readonly Guid GUID_Damper = new Guid("13541C28-8E33-11D0-9AD0-00A0C9A06E35");

        [StructLayout(LayoutKind.Sequential)]
        struct DIEFFECT
        {
            public uint dwSize, dwFlags, dwDuration, dwSamplePeriod, dwGain, dwTriggerButton, dwTriggerRepeatInterval, cAxes;
            public IntPtr rgdwAxes, rglDirection, lpEnvelope;
            public uint cbTypeSpecificParams;
            public IntPtr lpvTypeSpecificParams;
            public uint dwStartDelay;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DICONDITION
        {
            public int lOffset, lPositiveCoefficient, lNegativeCoefficient;
            public uint dwPositiveSaturation, dwNegativeSaturation;
            public int lDeadBand;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DIPERIODIC
        {
            public uint dwMagnitude;
            public int lOffset;
            public uint dwPhase, dwPeriod;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DIOBJECTDATAFORMAT
        {
            public IntPtr pguid;
            public uint dwOfs, dwType, dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DIDATAFORMAT
        {
            public uint dwSize, dwObjSize, dwFlags, dwDataSize, dwNumObjs;
            public IntPtr rgodf;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DIPROPDWORD
        {
            public uint dwSize, dwHeaderSize, dwObj, dwHow, dwData;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateDirectInput(IntPtr instance, uint version, ref Guid iid, out IntPtr directInput, IntPtr outer);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate uint ReleaseCall(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int EnumCallback(IntPtr deviceInstance, IntPtr reference);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int EnumDevicesCall(IntPtr self, uint deviceClass, EnumCallback callback, IntPtr reference, uint flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateDeviceCall(IntPtr self, ref Guid instance, out IntPtr device, IntPtr outer);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int SimpleCall(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int PointerCall(IntPtr self, IntPtr data);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int SetPropertyCall(IntPtr self, IntPtr property, IntPtr header);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CooperativeCall(IntPtr self, IntPtr window, uint flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CommandCall(IntPtr self, uint command);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int CreateEffectCall(IntPtr self, ref Guid type, IntPtr effect, out IntPtr created, IntPtr outer);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int SetParametersCall(IntPtr self, IntPtr effect, uint flags);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int StartCall(IntPtr self, uint iterations, uint flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr LoadLibraryW(string file);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr GetModuleHandleW(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr FindWindowW(string className, string title);

        readonly List<IntPtr> memory = new List<IntPtr>();
        IntPtr input, device, spring, damper, shaker;
        IntPtr axes, direction, springParams, damperParams, shakeParams, effectBuffer;
        int lastSpring = -1, lastDamper = -1;
        long nextUpdate;
        bool errorLogged;

        public bool Ready;
        public string DeviceName = "";

        public static IntPtr GameWindow()
        {
            IntPtr window = IntPtr.Zero;
            try { window = Process.GetCurrentProcess().MainWindowHandle; }
            catch (Exception ex) { Log.Write("Ventana del juego: " + ex.Message); }
            if (window == IntPtr.Zero) window = FindWindowW("grcWindow", null);
            return window;
        }

        static T Slot<T>(IntPtr comObject, int index)
        {
            IntPtr table = Marshal.ReadIntPtr(comObject);
            IntPtr function = Marshal.ReadIntPtr(table, index * IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(function, typeof(T));
        }

        static Guid ReadGuid(IntPtr source, int offset)
        {
            byte[] bytes = new byte[16];
            Marshal.Copy(IntPtr.Add(source, offset), bytes, 0, 16);
            return new Guid(bytes);
        }

        IntPtr Alloc(int size)
        {
            IntPtr block = Marshal.AllocHGlobal(size);
            for (int i = 0; i < size; i++) Marshal.WriteByte(block, i, 0);
            memory.Add(block);
            return block;
        }

        IntPtr Store(object structure)
        {
            IntPtr block = Alloc(Marshal.SizeOf(structure));
            Marshal.StructureToPtr(structure, block, false);
            return block;
        }

        bool Fail(string reason, int hr, out string error)
        {
            error = hr >= 0 ? reason : reason + " (código 0x" + hr.ToString("X8") + ")";
            Stop();
            return false;
        }

        public bool Start(IntPtr window, out string error)
        {
            Stop();
            error = null;
            try
            {
                IntPtr library = LoadLibraryW(Path.Combine(Environment.SystemDirectory, "dinput8.dll"));
                if (library == IntPtr.Zero) return Fail("no se puede abrir DirectInput", 0, out error);
                IntPtr entry = GetProcAddress(library, "DirectInput8Create");
                if (entry == IntPtr.Zero) return Fail("DirectInput no está disponible", 0, out error);

                CreateDirectInput create = (CreateDirectInput)Marshal.GetDelegateForFunctionPointer(entry, typeof(CreateDirectInput));
                Guid iid = IID_IDirectInput8W;
                int hr = create(GetModuleHandleW(null), DIRECTINPUT_VERSION, ref iid, out input, IntPtr.Zero);
                if (hr < 0 || input == IntPtr.Zero) return Fail("DirectInput no arranca", hr, out error);

                Guid chosen = Guid.Empty;
                string name = "";
                EnumCallback collect = delegate(IntPtr instance, IntPtr reference)
                {
                    byte[] product = ReadGuid(instance, 20).ToByteArray();
                    if ((product[0] | (product[1] << 8)) == Wheel.ThrustmasterVendor && chosen == Guid.Empty)
                    {
                        chosen = ReadGuid(instance, 4);
                        name = Marshal.PtrToStringUni(IntPtr.Add(instance, 560));
                    }
                    return 1; // seguir buscando
                };
                hr = Slot<EnumDevicesCall>(input, 4)(input, DI8DEVCLASS_GAMECTRL, collect, IntPtr.Zero, DIEDFL_ATTACHEDONLY | DIEDFL_FORCEFEEDBACK);
                GC.KeepAlive(collect);
                if (chosen == Guid.Empty)
                    return Fail("Windows no ofrece fuerza para el volante; revisa el driver de Thrustmaster", hr, out error);
                DeviceName = name;

                hr = Slot<CreateDeviceCall>(input, 3)(input, ref chosen, out device, IntPtr.Zero);
                if (hr < 0 || device == IntPtr.Zero) return Fail("no se puede abrir el volante", hr, out error);

                // Formato de datos mínimo: solo el eje del volante (es el único con motor).
                IntPtr axisGuid = Alloc(16);
                Marshal.Copy(GUID_XAxis.ToByteArray(), 0, axisGuid, 16);
                DIOBJECTDATAFORMAT axisFormat = new DIOBJECTDATAFORMAT();
                axisFormat.pguid = axisGuid;
                axisFormat.dwType = DIDFT_AXIS | DIDFT_ANYINSTANCE;
                DIDATAFORMAT format = new DIDATAFORMAT();
                format.dwSize = (uint)Marshal.SizeOf(typeof(DIDATAFORMAT));
                format.dwObjSize = (uint)Marshal.SizeOf(typeof(DIOBJECTDATAFORMAT));
                format.dwFlags = DIDF_ABSAXIS;
                format.dwDataSize = 4;
                format.dwNumObjs = 1;
                format.rgodf = Store(axisFormat);
                hr = Slot<PointerCall>(device, 11)(device, Store(format));
                if (hr < 0) return Fail("el volante no acepta el formato de datos", hr, out error);

                hr = Slot<CooperativeCall>(device, 13)(device, window, DISCL_EXCLUSIVE | DISCL_BACKGROUND);
                if (hr < 0) return Fail("no se puede tomar el control de la fuerza", hr, out error);

                DIPROPDWORD autoCenter = new DIPROPDWORD();
                autoCenter.dwSize = 20;
                autoCenter.dwHeaderSize = 16;
                hr = Slot<SetPropertyCall>(device, 6)(device, new IntPtr(DIPROP_AUTOCENTER), Store(autoCenter));
                if (hr < 0) Log.Write("No se pudo quitar el auto-centrado: 0x" + hr.ToString("X8"));

                hr = Slot<SimpleCall>(device, 7)(device); // Acquire
                if (hr < 0) return Fail("otro programa está usando la fuerza del volante (cierra x360ce y similares)", hr, out error);

                CommandCall command = Slot<CommandCall>(device, 22);
                command(device, DISFFC_RESET);
                command(device, DISFFC_SETACTUATORSON);

                axes = Alloc(4);      // posición del eje en el formato de datos: 0
                direction = Alloc(4); // con un solo eje no hay dirección
                springParams = Alloc(Marshal.SizeOf(typeof(DICONDITION)));
                damperParams = Alloc(Marshal.SizeOf(typeof(DICONDITION)));
                shakeParams = Alloc(Marshal.SizeOf(typeof(DIPERIODIC)));
                effectBuffer = Alloc(Marshal.SizeOf(typeof(DIEFFECT)));
                WriteCondition(springParams, 0);
                WriteCondition(damperParams, 0);

                spring = CreateEffect(GUID_Spring, springParams, Marshal.SizeOf(typeof(DICONDITION)), INFINITE, out hr);
                if (spring == IntPtr.Zero) return Fail("el volante no acepta el efecto de centrado", hr, out error);
                damper = CreateEffect(GUID_Damper, damperParams, Marshal.SizeOf(typeof(DICONDITION)), INFINITE, out hr);
                if (damper == IntPtr.Zero) Log.Write("Sin amortiguación: 0x" + hr.ToString("X8"));
                WriteShake(0);
                shaker = CreateEffect(GUID_Sine, shakeParams, Marshal.SizeOf(typeof(DIPERIODIC)), 200000, out hr);
                if (shaker == IntPtr.Zero) Log.Write("Sin golpes: 0x" + hr.ToString("X8"));

                hr = Slot<StartCall>(spring, 7)(spring, 1, 0);
                if (hr < 0) return Fail("no se puede arrancar la fuerza", hr, out error);
                if (damper != IntPtr.Zero) Slot<StartCall>(damper, 7)(damper, 1, 0);

                lastSpring = -1;
                lastDamper = -1;
                errorLogged = false;
                Ready = true;
                Log.Write("Fuerza activada en: " + DeviceName);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write(ex.ToString());
                return Fail(ex.Message, 0, out error);
            }
        }

        void FillEffect(IntPtr parameters, int size, uint duration)
        {
            DIEFFECT effect = new DIEFFECT();
            effect.dwSize = (uint)Marshal.SizeOf(typeof(DIEFFECT));
            effect.dwFlags = DIEFF_CARTESIAN | DIEFF_OBJECTOFFSETS;
            effect.dwDuration = duration;
            effect.dwGain = 10000;
            effect.dwTriggerButton = DIEB_NOTRIGGER;
            effect.cAxes = 1;
            effect.rgdwAxes = axes;
            effect.rglDirection = direction;
            effect.cbTypeSpecificParams = (uint)size;
            effect.lpvTypeSpecificParams = parameters;
            Marshal.StructureToPtr(effect, effectBuffer, false);
        }

        IntPtr CreateEffect(Guid type, IntPtr parameters, int size, uint duration, out int hr)
        {
            FillEffect(parameters, size, duration);
            IntPtr created;
            hr = Slot<CreateEffectCall>(device, 18)(device, ref type, effectBuffer, out created, IntPtr.Zero);
            return hr >= 0 ? created : IntPtr.Zero;
        }

        static void WriteCondition(IntPtr target, int strength)
        {
            DICONDITION condition = new DICONDITION();
            condition.lPositiveCoefficient = strength;
            condition.lNegativeCoefficient = strength;
            condition.dwPositiveSaturation = 10000;
            condition.dwNegativeSaturation = 10000;
            Marshal.StructureToPtr(condition, target, false);
        }

        void WriteShake(int magnitude)
        {
            DIPERIODIC periodic = new DIPERIODIC();
            periodic.dwMagnitude = (uint)magnitude;
            periodic.dwPeriod = 60000; // microsegundos
            Marshal.StructureToPtr(periodic, shakeParams, false);
        }

        static bool Lost(int hr)
        {
            return hr == unchecked((int)0x8007001E)   // entrada perdida
                || hr == unchecked((int)0x8007000C)   // no adquirido
                || hr == unchecked((int)0x80040205);  // sin acceso exclusivo
        }

        void Send(IntPtr effect, IntPtr parameters, int size, uint duration, uint flags)
        {
            FillEffect(parameters, size, duration);
            SetParametersCall set = Slot<SetParametersCall>(effect, 6);
            int hr = set(effect, effectBuffer, flags);
            if (Lost(hr) && Slot<SimpleCall>(device, 7)(device) >= 0)
            {
                Slot<StartCall>(spring, 7)(spring, 1, 0);
                if (damper != IntPtr.Zero) Slot<StartCall>(damper, 7)(damper, 1, 0);
                FillEffect(parameters, size, duration);
                hr = set(effect, effectBuffer, flags | DIEP_START);
                lastSpring = -1;
                lastDamper = -1;
            }
            if (hr < 0 && !errorLogged)
            {
                errorLogged = true;
                Log.Write("La fuerza ha dado un error: 0x" + hr.ToString("X8"));
            }
        }

        static bool Changed(int value, int last)
        {
            return last < 0 || Math.Abs(value - last) >= 150 || (value == 0) != (last == 0);
        }

        // Fuerzas entre 0 y 1. Se manda al volante como mucho 30 veces por segundo.
        public void Update(float centering, float weight, long now)
        {
            if (!Ready || now < nextUpdate) return;
            int s = (int)(Num.Clamp01(centering) * 10000f);
            int d = (int)(Num.Clamp01(weight) * 10000f);
            if (!Changed(s, lastSpring) && !Changed(d, lastDamper)) return;
            nextUpdate = now + 33;
            if (Changed(s, lastSpring))
            {
                lastSpring = s;
                WriteCondition(springParams, s);
                Send(spring, springParams, Marshal.SizeOf(typeof(DICONDITION)), INFINITE, DIEP_TYPESPECIFICPARAMS);
            }
            if (damper != IntPtr.Zero && Changed(d, lastDamper))
            {
                lastDamper = d;
                WriteCondition(damperParams, d);
                Send(damper, damperParams, Marshal.SizeOf(typeof(DICONDITION)), INFINITE, DIEP_TYPESPECIFICPARAMS);
            }
        }

        public void Shake(float strength, int milliseconds)
        {
            if (!Ready || shaker == IntPtr.Zero || strength <= 0f) return;
            WriteShake((int)(Num.Clamp01(strength) * 10000f));
            Send(shaker, shakeParams, Marshal.SizeOf(typeof(DIPERIODIC)), (uint)milliseconds * 1000u, DIEP_DURATION | DIEP_TYPESPECIFICPARAMS);
            Slot<StartCall>(shaker, 7)(shaker, 1, 0);
        }

        static void ReleaseEffect(ref IntPtr effect)
        {
            if (effect == IntPtr.Zero) return;
            try
            {
                Slot<SimpleCall>(effect, 8)(effect);   // Stop
                Slot<SimpleCall>(effect, 11)(effect);  // Unload
                Slot<ReleaseCall>(effect, 2)(effect);
            }
            catch (Exception ex) { Log.Write("Al soltar un efecto: " + ex.Message); }
            effect = IntPtr.Zero;
        }

        public void Stop()
        {
            Ready = false;
            ReleaseEffect(ref shaker);
            ReleaseEffect(ref damper);
            ReleaseEffect(ref spring);
            try
            {
                if (device != IntPtr.Zero)
                {
                    CommandCall command = Slot<CommandCall>(device, 22);
                    command(device, DISFFC_STOPALL);
                    command(device, DISFFC_RESET);
                    Slot<SimpleCall>(device, 8)(device); // Unacquire
                    Slot<ReleaseCall>(device, 2)(device);
                }
                if (input != IntPtr.Zero) Slot<ReleaseCall>(input, 2)(input);
            }
            catch (Exception ex) { Log.Write("Al cerrar la fuerza: " + ex.Message); }
            device = IntPtr.Zero;
            input = IntPtr.Zero;
            foreach (IntPtr block in memory) Marshal.FreeHGlobal(block);
            memory.Clear();
        }
    }

    // =====================================================================================
    //  Dibujo en pantalla (coordenadas sobre 720 de alto)
    // =====================================================================================
    internal static class Paint
    {
        public const int Middle = 0, Left = 1, Right = 2;
        public static float Width = 1280f;

        public static readonly Color White = Color.FromArgb(255, 240, 240, 240);
        public static readonly Color Black = Color.FromArgb(255, 10, 10, 12);
        public static readonly Color Gray = Color.FromArgb(255, 165, 165, 172);
        public static readonly Color Accent = Color.FromArgb(255, 45, 170, 255);
        public static readonly Color Amber = Color.FromArgb(255, 255, 190, 50);
        public static readonly Color Red = Color.FromArgb(255, 255, 90, 80);
        public static readonly Color Green = Color.FromArgb(255, 90, 210, 120);
        public static readonly Color Panel = Color.FromArgb(215, 14, 14, 18);
        public static readonly Color Header = Color.FromArgb(245, 8, 8, 10);
        public static readonly Color Selected = Color.FromArgb(240, 238, 238, 240);
        public static readonly Color Track = Color.FromArgb(255, 55, 55, 62);

        public static void Begin()
        {
            float aspect = N.Get<float>(N.GET_ASPECT_RATIO, false);
            Width = aspect > 1f && aspect < 4f ? 720f * aspect : 1280f;
        }

        public static void Rect(float x, float y, float w, float h, Color c)
        {
            N.Call(N.DRAW_RECT, (x + w * 0.5f) / Width, (y + h * 0.5f) / 720f, w / Width, h / 720f, (int)c.R, (int)c.G, (int)c.B, (int)c.A);
        }

        public static void Text(string text, float x, float y, float scale, Color c, int font, int align, float wrap)
        {
            if (string.IsNullOrEmpty(text)) return;
            N.Call(N.SET_TEXT_FONT, font);
            N.Call(N.SET_TEXT_SCALE, scale, scale);
            N.Call(N.SET_TEXT_COLOUR, (int)c.R, (int)c.G, (int)c.B, (int)c.A);
            N.Call(N.SET_TEXT_JUSTIFICATION, align);
            if (align == Right) N.Call(N.SET_TEXT_WRAP, wrap > 0f ? (x - wrap) / Width : 0f, x / Width);
            else if (align == Middle) N.Call(N.SET_TEXT_WRAP, wrap > 0f ? (x - wrap * 0.5f) / Width : 0f, wrap > 0f ? (x + wrap * 0.5f) / Width : 1f);
            else if (wrap > 0f) N.Call(N.SET_TEXT_WRAP, x / Width, (x + wrap) / Width);
            N.Call(N.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "CELL_EMAIL_BCON");
            N.PushText(text);
            N.Call(N.END_TEXT_COMMAND_DISPLAY_TEXT, x / Width, y / 720f);
        }

        // Barra de 0 a 1, o desde el centro (-1 a 1)
        public static void Bar(float x, float y, float w, float h, float value, bool fromCenter, Color color)
        {
            Rect(x, y, w, h, Track);
            if (fromCenter)
            {
                float half = w * 0.5f, size = half * Num.Clamp(value, -1f, 1f);
                if (size >= 0f) Rect(x + half, y, size, h, color);
                else Rect(x + half + size, y, -size, h, color);
                Rect(x + half - 1f, y - 2f, 2f, h + 4f, White);
            }
            else Rect(x, y, w * Num.Clamp01(value), h, color);
        }

        public static void Notify(string message)
        {
            N.Call(N.BEGIN_TEXT_COMMAND_THEFEED_POST, "CELL_EMAIL_BCON");
            N.PushText(message);
            N.Call(N.END_TEXT_COMMAND_THEFEED_POST_TICKER, false, true);
        }

        public static void Sound(string name)
        {
            N.Call(N.PLAY_SOUND_FRONTEND, -1, name, "HUD_FRONTEND_DEFAULT_SOUNDSET", true);
        }
    }

    // =====================================================================================
    //  Pantalla de inicio
    // =====================================================================================
    internal static class SplashArt
    {
        // Compone la imagen a la resolución de la pantalla, con los errores en el hueco negro.
        public static void Render(string imagePath, int width, int height, IList<Problem> problems, string output)
        {
            if (width < 640 || height < 360) { width = 1920; height = 1080; }
            if (width > 2560) { height = (int)Math.Round(height * 2560.0 / width); width = 2560; }

            using (Bitmap canvas = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(canvas))
                {
                    g.Clear(Color.Black);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                    // La plantilla está pensada en 1920x1080
                    float unit = Math.Min(width / 1920f, height / 1080f);
                    float left = (width - 1920f * unit) / 2f;
                    float top = (height - 1080f * unit) / 2f;

                    if (File.Exists(imagePath))
                    {
                        using (Image art = Image.FromFile(imagePath))
                        {
                            float k = Math.Min(width / (float)art.Width, height / (float)art.Height);
                            float w = art.Width * k, h = art.Height * k;
                            g.DrawImage(art, (width - w) / 2f, (height - h) / 2f, w, h);
                        }
                    }
                    else
                    {
                        Center(g, "GWC", 150f * unit, FontStyle.Bold, Color.White, width / 2f, top + 40f * unit);
                        Center(g, "Grand Wheel Control made by Lavarey", 34f * unit, FontStyle.Regular, Color.White, width / 2f, top + 1005f * unit);
                    }

                    if (problems.Count > 0)
                    {
                        DrawProblems(g, problems, unit, left, top);
                        Center(g, "Pulsa Enter o un botón del volante para continuar  ·  Menú: botón PS", 22f * unit,
                               FontStyle.Regular, Color.FromArgb(150, 150, 155), width / 2f, top + 958f * unit);
                    }
                }
                canvas.Save(output, ImageFormat.Png);
            }
        }

        static void Center(Graphics g, string text, float size, FontStyle style, Color color, float x, float y)
        {
            using (DFont font = new DFont("Segoe UI", size, style, GraphicsUnit.Pixel))
            using (Brush brush = new SolidBrush(color))
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                g.DrawString(text, font, brush, x, y, format);
            }
        }

        static float Measure(Graphics g, IList<Problem> problems, float size, float width, float gap)
        {
            float total = 0f;
            using (DFont body = new DFont("Segoe UI", size, FontStyle.Regular, GraphicsUnit.Pixel))
                foreach (Problem p in problems) total += g.MeasureString(p.Text, body, (int)width).Height + gap;
            return total;
        }

        static void DrawProblems(Graphics g, IList<Problem> problems, float unit, float left, float top)
        {
            bool serious = false;
            foreach (Problem p in problems) serious |= p.Serious;
            Color accent = serious ? Color.FromArgb(255, 90, 80) : Color.FromArgb(255, 190, 50);
            float areaTop = top + 490f * unit, areaHeight = 455f * unit, gap = 14f * unit;
            float textLeft = left + 330f * unit, textWidth = 1300f * unit;
            float headingSize = 40f * unit, headingHeight = headingSize * 1.6f;

            // La letra más grande con la que quepa todo
            float size = 30f * unit;
            while (size > 17f * unit && Measure(g, problems, size, textWidth, gap) > areaHeight - headingHeight) size -= 1f * unit;
            float total = headingHeight + Measure(g, problems, size, textWidth, gap);
            float y = areaTop + Math.Max(0f, (areaHeight - total) / 2f);

            Center(g, serious ? "Algo no ha cargado bien" : "GWC ha cargado, pero con avisos", headingSize,
                   FontStyle.Bold, accent, left + 960f * unit, y);
            y += headingHeight;

            using (DFont body = new DFont("Segoe UI", size, FontStyle.Regular, GraphicsUnit.Pixel))
            using (Brush ink = new SolidBrush(Color.FromArgb(235, 235, 235)))
            {
                foreach (Problem p in problems)
                {
                    float h = g.MeasureString(p.Text, body, (int)textWidth).Height;
                    if (y + h > areaTop + areaHeight + 2f)
                    {
                        g.DrawString("Hay más: míralos en el menú > Diagnóstico.", body, ink, textLeft, y);
                        break;
                    }
                    using (Brush dot = new SolidBrush(p.Serious ? Color.FromArgb(255, 90, 80) : Color.FromArgb(255, 190, 50)))
                        g.FillEllipse(dot, textLeft - 34f * unit, y + size * 0.42f, 15f * unit, 15f * unit);
                    g.DrawString(p.Text, body, ink, new RectangleF(textLeft, y, textWidth, h + 2f));
                    y += h + gap;
                }
            }
        }
    }

    internal sealed class SplashScreen
    {
        readonly Problems problems;
        readonly string imagePath;
        CustomSprite sprite;
        int drawnVersion = -1, serial;
        long started, ready = -1, shown = -1;
        bool preview;
        public bool Active;
        public float Seconds = 6f;

        public SplashScreen(Problems problems, string imagePath)
        {
            this.problems = problems;
            this.imagePath = imagePath;
        }

        // Para mostrarla una sola vez por partida (y no al recargar los mods)
        public static bool AlreadyShownThisSession()
        {
            try
            {
                Process me = Process.GetCurrentProcess();
                string id = me.Id + "|" + me.StartTime.Ticks;
                string file = Path.Combine(Path.GetTempPath(), "GWC_sesion.txt");
                if (File.Exists(file) && File.ReadAllText(file) == id) return true;
                File.WriteAllText(file, id);
            }
            catch (Exception ex) { Log.Write("Sesión: " + ex.Message); }
            return false;
        }

        public static void CleanOldImages()
        {
            try
            {
                foreach (string file in Directory.GetFiles(Path.GetTempPath(), "GWC_inicio_*.png"))
                {
                    try { File.Delete(file); }
                    catch { }
                }
            }
            catch { }
        }

        public void Begin(long now, bool isPreview)
        {
            Active = true;
            preview = isPreview;
            started = now;
            ready = -1;
            shown = -1;
            drawnVersion = -1;
        }

        public void Tick(long now, bool skip)
        {
            bool loading = !preview && N.Get<bool>(N.GET_IS_LOADING_SCREEN_ACTIVE);
            if (drawnVersion != problems.Version) Compose();
            Show();

            if (loading)
            {
                ready = -1;
                shown = -1;
            }
            else
            {
                if (ready < 0) ready = now;
                bool faded = !preview && N.Get<bool>(N.IS_SCREEN_FADED_OUT);
                if (shown < 0 && (!faded || now - ready > 15000)) shown = now;
                if (!preview)
                {
                    N.Call(N.HIDE_HUD_AND_RADAR_THIS_FRAME);
                    N.Call(N.DISABLE_ALL_CONTROL_ACTIONS, 0);
                }
            }

            float limit = Seconds + (problems.List.Count > 0 ? 9f : 0f);
            if (shown >= 0 && now - shown >= (long)(limit * 1000f)) Active = false;
            if (skip && ((shown >= 0 && now - shown > 800) || now - started > 30000)) Active = false;
            if (now - started > 180000) Active = false; // nunca bloquear el juego
        }

        void Compose()
        {
            drawnVersion = problems.Version;
            try
            {
                Size screen = GTA.UI.Screen.Resolution;
                string file = Path.Combine(Path.GetTempPath(), "GWC_inicio_" + Process.GetCurrentProcess().Id + "_" + (++serial) + ".png");
                SplashArt.Render(imagePath, screen.Width, screen.Height, problems.List, file);
                sprite = new CustomSprite(file, new SizeF(1280f, 720f), new PointF(0f, 0f), Color.White);
            }
            catch (Exception ex)
            {
                Log.Write("No se pudo preparar la pantalla de inicio: " + ex);
                sprite = null;
            }
        }

        void Show()
        {
            if (sprite != null)
            {
                sprite.Draw();
                return;
            }
            // Plan B sin imagen: texto del propio juego
            N.Call(N.SET_SCRIPT_GFX_DRAW_ORDER, 7);
            Paint.Rect(0f, 0f, Paint.Width, 720f, Color.Black);
            Paint.Text("GWC", Paint.Width / 2f, 60f, 1.8f, Color.White, 7, Paint.Middle, 0f);
            Paint.Text("Grand Wheel Control made by Lavarey", 20f, 680f, 0.4f, Color.White, 0, Paint.Left, 0f);
            float y = 280f;
            foreach (Problem p in problems.List)
            {
                Paint.Text(p.Text, Paint.Width / 2f, y, 0.38f, p.Serious ? Paint.Red : Paint.Amber, 0, Paint.Middle, 900f);
                y += 62f;
            }
            N.Call(N.SET_SCRIPT_GFX_DRAW_ORDER, 4);
        }
    }

    // =====================================================================================
    //  Menú
    // =====================================================================================
    internal class MenuItem
    {
        public string Label = "";
        public string Help = "";
        public virtual bool Selectable { get { return true; } }
        public virtual bool Repeats { get { return false; } }
        public virtual bool Adjustable { get { return false; } }
        public virtual string Title { get { return Label; } }
        public virtual string Value { get { return ""; } }
        // +1 derecha, -1 izquierda. Devuelve false si "izquierda" debe significar "volver".
        public virtual bool Press(int direction) { return false; }
    }

    internal sealed class ActionItem : MenuItem
    {
        readonly Action action;
        readonly Func<string> value;

        public ActionItem(string label, string help, Action action, Func<string> value)
        {
            Label = label;
            Help = help;
            this.action = action;
            this.value = value;
        }

        public override string Value { get { return value == null ? "" : value(); } }

        public override bool Press(int direction)
        {
            if (direction < 0) return false;
            action();
            return true;
        }
    }

    internal sealed class NumberItem : MenuItem
    {
        readonly Func<float> get;
        readonly Action<float> set;
        readonly float min, max, step;
        readonly string format;

        public NumberItem(string label, string help, Func<float> get, Action<float> set, float min, float max, float step, string format)
        {
            Label = label;
            Help = help;
            this.get = get;
            this.set = set;
            this.min = min;
            this.max = max;
            this.step = step;
            this.format = format;
        }

        public override bool Repeats { get { return true; } }
        public override bool Adjustable { get { return true; } }
        public override string Value { get { return string.Format(CultureInfo.CurrentCulture, format, get()); } }

        public override bool Press(int direction)
        {
            double next = Math.Round((get() + direction * step) / step) * step;
            set(Num.Clamp((float)Math.Round(next, 3), min, max));
            return true;
        }
    }

    internal sealed class ToggleItem : MenuItem
    {
        readonly Func<bool> get;
        readonly Action<bool> set;

        public ToggleItem(string label, string help, Func<bool> get, Action<bool> set)
        {
            Label = label;
            Help = help;
            this.get = get;
            this.set = set;
        }

        public override bool Adjustable { get { return true; } }
        public override string Value { get { return get() ? "Sí" : "No"; } }

        public override bool Press(int direction)
        {
            set(!get());
            return true;
        }
    }

    internal sealed class ChoiceItem : MenuItem
    {
        readonly Func<int> get;
        readonly Action<int> set;
        readonly int[] values;
        readonly string[] names;

        public ChoiceItem(string label, string help, Func<int> get, Action<int> set, int[] values, string[] names)
        {
            Label = label;
            Help = help;
            this.get = get;
            this.set = set;
            this.values = values;
            this.names = names;
        }

        public override bool Adjustable { get { return true; } }

        public override string Value
        {
            get
            {
                int index = Array.IndexOf(values, get());
                return index < 0 ? get().ToString() : names[index];
            }
        }

        public override bool Press(int direction)
        {
            int current = get(), index = Array.IndexOf(values, current);
            if (index < 0)
            {
                // Valor que no está en la lista (puesto a mano en el .ini): ir al más cercano
                index = 0;
                for (int i = 1; i < values.Length; i++)
                    if (Math.Abs(values[i] - current) < Math.Abs(values[index] - current)) index = i;
            }
            else index = (index + direction + values.Length) % values.Length;
            set(values[index]);
            return true;
        }
    }

    internal sealed class ButtonItem : MenuItem
    {
        public readonly Func<int> Get;
        public readonly Action<int> Set;
        public readonly bool Clearable;
        readonly Action<ButtonItem> capture;

        public ButtonItem(string label, string help, Func<int> get, Action<int> set, bool clearable, Action<ButtonItem> capture)
        {
            Label = label;
            Help = help;
            Get = get;
            Set = set;
            Clearable = clearable;
            this.capture = capture;
        }

        public static string Name(int code)
        {
            if (code == 0) return "—";
            if (code == 101) return "Cruceta arriba";
            if (code == 102) return "Cruceta derecha";
            if (code == 103) return "Cruceta abajo";
            if (code == 104) return "Cruceta izquierda";
            return "Botón " + code;
        }

        public override string Value { get { return Name(Get()); } }

        public override bool Press(int direction)
        {
            if (direction > 0) { capture(this); return true; }
            if (Clearable && Get() != 0) { Set(0); return true; }
            return false;
        }
    }

    internal sealed class InfoItem : MenuItem
    {
        readonly Func<string> text;
        readonly bool selectable; // en listas largas, para poder desplazarse

        public InfoItem(Func<string> text) { this.text = text; }
        public InfoItem(string fixedText, bool selectable)
        {
            text = delegate { return fixedText; };
            this.selectable = selectable;
        }

        public override bool Selectable { get { return selectable; } }
        public override string Title { get { return text(); } }
    }

    internal sealed class MenuPage
    {
        public readonly string Name;
        public List<MenuItem> Items = new List<MenuItem>();
        public Action<MenuPage> Refresh; // para las páginas que cambian solas
        public int Selected, Scroll;

        public MenuPage(string name) { Name = name; }
        public void Add(MenuItem item) { Items.Add(item); }

        public void Settle()
        {
            if (Items.Count == 0) return;
            Selected = Math.Max(0, Math.Min(Selected, Items.Count - 1));
            if (Items[Selected].Selectable) return;
            for (int i = 0; i < Items.Count; i++)
                if (Items[i].Selectable) { Selected = i; return; }
        }
    }

    internal struct MenuKeys
    {
        public bool Up, Down, Left, Right, Repeated;
    }

    internal sealed class GwcMenu
    {
        const int MaxRows = 12;
        const float X = 40f, Y = 40f, W = 520f, RowHeight = 31f;

        readonly Stack<MenuPage> path = new Stack<MenuPage>();
        public MenuPage Root;
        public bool Visible;
        public bool Dirty;
        public ButtonItem Capturing;
        public long CaptureSince;
        string flash;
        long flashUntil;

        public MenuPage Current { get { return path.Count > 0 ? path.Peek() : Root; } }

        public void Open()
        {
            path.Clear();
            Enter(Root);
            Visible = true;
            flashUntil = 0;
        }

        public void Enter(MenuPage page)
        {
            path.Push(page);
            if (page.Refresh != null) page.Refresh(page);
            page.Settle();
        }

        public void Back()
        {
            if (Capturing != null) { Capturing = null; return; }
            if (path.Count > 1) path.Pop();
            else Close();
        }

        public void Close()
        {
            Visible = false;
            Capturing = null;
        }

        public void Flash(string message, long now)
        {
            flash = message;
            flashUntil = now + 3500;
        }

        public void Navigate(MenuKeys keys)
        {
            MenuPage page = Current;
            if (page.Refresh != null) page.Refresh(page);
            page.Settle();
            if (keys.Up) Move(page, -1);
            if (keys.Down) Move(page, 1);
            if (keys.Left || keys.Right)
            {
                MenuItem item = page.Items[page.Selected];
                if (keys.Repeated && !item.Repeats) return;
                int direction = keys.Right ? 1 : -1;
                if (item.Press(direction))
                {
                    Dirty = true;
                    Paint.Sound(item.Adjustable ? "NAV_LEFT_RIGHT" : "SELECT");
                }
                else if (direction < 0)
                {
                    Back();
                    Paint.Sound("BACK");
                }
            }
        }

        void Move(MenuPage page, int step)
        {
            int count = page.Items.Count;
            for (int i = 1; i <= count; i++)
            {
                int k = ((page.Selected + step * i) % count + count) % count;
                if (!page.Items[k].Selectable) continue;
                page.Selected = k;
                break;
            }
            Paint.Sound("NAV_UP_DOWN");
        }

        public void Draw(long now)
        {
            MenuPage page = Current;
            if (page.Refresh != null) page.Refresh(page);
            page.Settle();

            Paint.Rect(X, Y, W, 70f, Paint.Header);
            Paint.Text("GWC", X + 16f, Y + 6f, 1.0f, Paint.White, 7, Paint.Left, 0f);
            Paint.Text(page.Name, X + W - 16f, Y + 24f, 0.42f, Paint.Gray, 0, Paint.Right, 0f);
            Paint.Rect(X, Y + 70f, W, 4f, Paint.Accent);

            int count = page.Items.Count;
            // Si la primera fila elegible no es la primera, que las informativas de arriba no se escondan
            if (page.Selected < page.Scroll) page.Scroll = page.Selected;
            if (page.Selected >= page.Scroll + MaxRows) page.Scroll = page.Selected - MaxRows + 1;
            bool anyBefore = false;
            for (int i = 0; i < page.Selected; i++) anyBefore |= page.Items[i].Selectable;
            if (!anyBefore && page.Selected < MaxRows) page.Scroll = 0;
            bool anyAfter = false;
            for (int i = page.Selected + 1; i < count; i++) anyAfter |= page.Items[i].Selectable;
            if (!anyAfter) page.Scroll = Math.Max(page.Scroll, Math.Min(page.Selected, count - MaxRows));
            page.Scroll = Math.Max(0, Math.Min(page.Scroll, count - MaxRows));

            float y = Y + 74f;
            for (int i = page.Scroll; i < count && i < page.Scroll + MaxRows; i++)
            {
                MenuItem item = page.Items[i];
                bool selected = i == page.Selected && item.Selectable;
                Paint.Rect(X, y, W, RowHeight, selected ? Paint.Selected : Paint.Panel);
                Color ink = selected ? Paint.Black : (item.Selectable ? Paint.White : Paint.Gray);
                float scale = item.Selectable ? 0.34f : 0.30f;
                Paint.Text(item.Title, X + 14f, y + 4f, scale, ink, 0, Paint.Left, 0f);
                string value = item.Value;
                if (value.Length > 0)
                {
                    if (selected && item.Adjustable) value = "<  " + value + "  >";
                    Paint.Text(value, X + W - 14f, y + 4f, scale, ink, 0, Paint.Right, 0f);
                }
                y += RowHeight;
            }
            if (page.Scroll > 0) Paint.Rect(X + W / 2f - 24f, Y + 74f, 48f, 3f, Paint.Accent);
            if (page.Scroll + MaxRows < count) Paint.Rect(X + W / 2f - 24f, y - 3f, 48f, 3f, Paint.Accent);

            y += 6f;
            Paint.Rect(X, y, W, 92f, Paint.Header);
            string help = Capturing != null ? (Capturing.Clearable ? "Pulsa el botón o la cruceta que quieras usar. PS o F10: cancelar."
                                                                   : "Pulsa el botón que quieras usar (la cruceta no vale). F10: cancelar.")
                        : (flashUntil > now ? flash : page.Items[page.Selected].Help);
            Color helpInk = Capturing != null || flashUntil > now ? Paint.Amber : Paint.White;
            Paint.Text(help, X + 14f, y + 6f, 0.30f, helpInk, 0, Paint.Left, W - 28f);
            y += 96f;
            Paint.Rect(X, y, W, 26f, Paint.Panel);
            Paint.Text("Cruceta: moverse y cambiar     PS: atrás     F10: cerrar", X + 14f, y + 2f, 0.27f, Paint.Gray, 0, Paint.Left, 0f);
        }
    }

    // Repetición al mantener pulsada la cruceta
    internal sealed class Repeater
    {
        int held = -1;
        long next;

        // 0 = nada, 1 = pulsación nueva, 2 = repetición
        public int Update(int direction, long now)
        {
            if (direction != held)
            {
                held = direction;
                next = now + 400;
                return direction >= 0 ? 1 : 0;
            }
            if (direction >= 0 && now >= next)
            {
                next = now + 90;
                return 2;
            }
            return 0;
        }

        // Ignora la dirección que ya está pulsada hasta que se suelte
        public void Consume(int direction)
        {
            held = direction;
            next = long.MaxValue;
        }
    }

    // =====================================================================================
    //  Asistente de calibración: detecta ejes, sentido y recorrido de cada cosa
    // =====================================================================================
    internal sealed class Calibrator
    {
        enum Stage { Intro, Rest, Right, Center, Gas, GasOff, Brake, BrakeOff, Done }

        public static readonly string[] AxisNames = { "X", "Y", "Z", "R (RZ)", "U", "V" };
        const float Range = 65535f;

        Stage stage;
        long stageStart, holdStart;
        float holdValue, progress;
        int holdAxis = -1, samples;
        readonly float[] rest = new float[6];
        readonly double[] sum = new double[6];

        public bool Active;
        public string Failure;
        public int SteerAxis, GasAxis, BrakeAxis;
        public bool SteerInverted;
        public float Center, GasRest, GasFull, BrakeRest, BrakeFull;

        public void Start(long now)
        {
            Active = true;
            Failure = null;
            Go(Stage.Intro, now);
        }

        public void Cancel()
        {
            Active = false;
        }

        void Go(Stage next, long now)
        {
            stage = next;
            stageStart = now;
            holdStart = now;
            holdAxis = -1;
            progress = 0f;
            if (next == Stage.Rest)
            {
                for (int i = 0; i < 6; i++) sum[i] = 0;
                samples = 0;
            }
        }

        // Devuelve true justo cuando hay resultados nuevos que aplicar
        public bool Update(WheelState s, bool connected, bool ok, long now)
        {
            if (!connected)
            {
                if (stage != Stage.Done) Go(Stage.Intro, now);
                return false;
            }
            if (stage != Stage.Intro && stage != Stage.Done && now - stageStart > 30000)
            {
                Failure = "No he detectado el movimiento. Calibración cancelada.";
                Active = false;
                return false;
            }
            int axis;
            switch (stage)
            {
                case Stage.Intro:
                    if (ok) Go(Stage.Rest, now);
                    break;
                case Stage.Rest:
                    for (int i = 0; i < 6; i++) sum[i] += s.Axis(i);
                    samples++;
                    progress = Math.Min(1f, (now - stageStart) / 1200f);
                    if (now - stageStart >= 1200)
                    {
                        for (int i = 0; i < 6; i++) rest[i] = (float)(sum[i] / samples);
                        Go(Stage.Right, now);
                    }
                    break;
                case Stage.Right:
                    axis = Biggest(s, -1, -1, 0.07f);
                    if (Steady(s, axis, 700, now))
                    {
                        SteerAxis = axis;
                        SteerInverted = s.Axis(axis) < rest[axis];
                        Go(Stage.Center, now);
                    }
                    break;
                case Stage.Center:
                    if (Near(s, SteerAxis, 0.035f, 500, now))
                    {
                        Center = rest[SteerAxis]; // la posición "recto" del principio
                        Go(Stage.Gas, now);
                    }
                    break;
                case Stage.Gas:
                    axis = Biggest(s, SteerAxis, -1, 0.30f);
                    if (Steady(s, axis, 700, now))
                    {
                        GasAxis = axis;
                        GasRest = rest[axis];
                        GasFull = s.Axis(axis);
                        Go(Stage.GasOff, now);
                    }
                    break;
                case Stage.GasOff:
                    if (Near(s, GasAxis, 0.08f, 300, now)) Go(Stage.Brake, now);
                    break;
                case Stage.Brake:
                    axis = Biggest(s, SteerAxis, GasAxis, 0.25f);
                    if (Steady(s, axis, 700, now))
                    {
                        BrakeAxis = axis;
                        BrakeRest = rest[axis];
                        BrakeFull = s.Axis(axis);
                        Go(Stage.BrakeOff, now);
                    }
                    break;
                case Stage.BrakeOff:
                    if (Near(s, BrakeAxis, 0.08f, 300, now))
                    {
                        Go(Stage.Done, now);
                        return true;
                    }
                    break;
                case Stage.Done:
                    if (ok) Active = false;
                    break;
            }
            return false;
        }

        int Biggest(WheelState s, int skip1, int skip2, float threshold)
        {
            int best = -1;
            float bestDelta = threshold * Range;
            for (int i = 0; i < 6; i++)
            {
                if (i == skip1 || i == skip2) continue;
                float delta = Math.Abs(s.Axis(i) - rest[i]);
                if (delta > bestDelta)
                {
                    best = i;
                    bestDelta = delta;
                }
            }
            return best;
        }

        bool Steady(WheelState s, int axis, int milliseconds, long now)
        {
            if (axis < 0)
            {
                holdAxis = -1;
                progress = 0f;
                return false;
            }
            float value = s.Axis(axis);
            if (axis != holdAxis || Math.Abs(value - holdValue) > 0.03f * Range)
            {
                holdAxis = axis;
                holdValue = value;
                holdStart = now;
            }
            progress = Math.Min(1f, (now - holdStart) / (float)milliseconds);
            return now - holdStart >= milliseconds;
        }

        bool Near(WheelState s, int axis, float tolerance, int milliseconds, long now)
        {
            if (Math.Abs(s.Axis(axis) - rest[axis]) > tolerance * Range)
            {
                holdStart = now;
                progress = 0f;
                return false;
            }
            progress = Math.Min(1f, (now - holdStart) / (float)milliseconds);
            return now - holdStart >= milliseconds;
        }

        public void Draw(bool connected)
        {
            float w = 660f, x = (Paint.Width - w) / 2f, y = 170f;
            string title = "Calibración", text = "", hint = "PS o Retroceso: cancelar";
            switch (stage)
            {
                case Stage.Intro:
                    text = "Hazlo con el coche parado. Suelta los pedales, pon el volante recto y pulsa la cruceta a la derecha (o Enter).";
                    break;
                case Stage.Rest:
                    title = "Calibración · 1 de 4";
                    text = "Un momento, sin tocar nada...";
                    break;
                case Stage.Right:
                    title = "Calibración · 2 de 4";
                    text = "Gira el volante a la DERECHA un cuarto de vuelta y aguántalo.";
                    break;
                case Stage.Center:
                    title = "Calibración · 2 de 4";
                    text = "Bien. Ahora ponlo recto otra vez.";
                    break;
                case Stage.Gas:
                    title = "Calibración · 3 de 4";
                    text = "Pisa el ACELERADOR a fondo y aguántalo.";
                    break;
                case Stage.GasOff:
                    title = "Calibración · 3 de 4";
                    text = "Bien. Suelta el acelerador.";
                    break;
                case Stage.Brake:
                    title = "Calibración · 4 de 4";
                    text = "Pisa el FRENO a fondo y aguántalo.";
                    break;
                case Stage.BrakeOff:
                    title = "Calibración · 4 de 4";
                    text = "Bien. Suelta el freno.";
                    break;
                case Stage.Done:
                    title = "¡Calibrado!";
                    text = "Volante: eje " + AxisNames[SteerAxis] + "  ·  Acelerador: eje " + AxisNames[GasAxis] + "  ·  Freno: eje " + AxisNames[BrakeAxis] + ". Ya está guardado.";
                    hint = "Cruceta derecha, Enter o PS: cerrar";
                    progress = 1f;
                    break;
            }
            if (!connected) text = "No detecto el volante. Conéctalo para seguir.";

            Paint.Rect(x, y, w, 220f, Paint.Header);
            Paint.Rect(x, y, w, 4f, Paint.Accent);
            Paint.Text(title, x + w / 2f, y + 18f, 0.55f, Paint.White, 0, Paint.Middle, 0f);
            Paint.Text(text, x + w / 2f, y + 72f, 0.40f, Paint.White, 0, Paint.Middle, w - 60f);
            Paint.Bar(x + 40f, y + 160f, w - 80f, 10f, progress, false, stage == Stage.Done ? Paint.Green : Paint.Accent);
            Paint.Text(hint, x + w / 2f, y + 184f, 0.30f, Paint.Gray, 0, Paint.Middle, 0f);
        }
    }
}

// =========================================================================================
//  El mod
// =========================================================================================
namespace GwcMod
{
    public class GwcScript : Script
    {
        const string Version = "1.0";
        static readonly int[] MenuBlockedControls = { 19, 27, 37, 80, 85, 172, 173, 174, 175, 176, 177, 199, 200, 201, 202 };

        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Problems problems = new Problems();
        readonly Wheel wheel = new Wheel();
        readonly ForceFeedback force = new ForceFeedback();
        readonly Calibrator wizard = new Calibrator();
        readonly Repeater repeater = new Repeater();
        readonly Queue<Keys> keys = new Queue<Keys>();

        Config cfg = new Config();
        GwcMenu menu;
        SplashScreen splash;
        string folder, configFile;

        int startup;
        bool firstRead = true, connected, welcomed, firstRun;
        WheelState current = WheelState.Empty(), previous = WheelState.Empty();
        long lastTick, lastSave, nextForceTry, testUntil, nextShake, lastSpeedTime, confirmResetUntil;
        int forceTries, lastVehicle, indicatorVehicle, blockPauseFrames, errorCount;
        float lastSpeed, lastSteer, fps = 60f;
        uint ignoredButtons;
        int ignoredPov = -1;
        bool gasArmed, brakeArmed, leftIndicator, rightIndicator, reopenMenu;

        public GwcScript()
        {
            Interval = 0;
            Tick += OnTick;
            KeyDown += OnKeyDown;
            Aborted += OnAborted;
        }

        void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (keys.Count < 32) keys.Enqueue(e.KeyCode);
        }

        void OnAborted(object sender, EventArgs e)
        {
            try
            {
                force.Stop();
                if (menu != null && menu.Dirty) cfg.Save(configFile);
                Log.Write("GWC detenido.");
            }
            catch { }
        }

        void OnTick(object sender, EventArgs e)
        {
            try
            {
                Step();
            }
            catch (Exception ex)
            {
                errorCount++;
                if (errorCount <= 5)
                {
                    Log.Write(ex.ToString());
                    problems.Set("fallo", true, "Error interno de GWC: " + ex.Message + " (detalles en GWC.log).");
                }
                if (errorCount == 1) Paint.Notify("~r~GWC:~s~ ha habido un error. Mira el menú > Diagnóstico.");
                keys.Clear();
            }
        }

        // ---------------------------------------------------------------- arranque
        void Load(long now)
        {
            string scripts = BaseDirectory;
            folder = File.Exists(Path.Combine(scripts, "splash.png")) && string.Equals(Path.GetFileName(scripts), "GWC", StringComparison.OrdinalIgnoreCase)
                ? scripts : Path.Combine(scripts, "GWC");
            try { Directory.CreateDirectory(folder); }
            catch (Exception ex) { problems.Set("carpeta", false, "No puedo crear la carpeta GWC: " + ex.Message); }
            Log.Start(Path.Combine(folder, "GWC.log"));
            Log.Write("GWC " + Version + " - cargador " + typeof(Script).Assembly.GetName().Version);

            configFile = Path.Combine(folder, "GWC.ini");
            cfg = Config.Load(configFile, problems);
            if (!File.Exists(configFile)) cfg.Save(configFile);

            CheckConflicts(scripts);
            string image = Path.Combine(folder, "splash.png");
            if (!File.Exists(image)) problems.Set("imagen", false, "Falta la imagen splash.png en la carpeta scripts\\GWC.");

            SplashScreen.CleanOldImages();
            splash = new SplashScreen(problems, image);
            BuildMenu();
            ReadWheel(now);
            lastTick = now;

            firstRun = !SplashScreen.AlreadyShownThisSession();
            if (firstRun && (cfg.PantallaInicio || problems.List.Count > 0))
            {
                splash.Seconds = cfg.DuracionInicio;
                splash.Begin(now, false);
            }
        }

        void CheckConflicts(string scripts)
        {
            try
            {
                string game = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
                List<string> found = new List<string>();
                foreach (string file in new string[] { "Gears.asi", "GTAV_Peripherals.asi" })
                    if (File.Exists(Path.Combine(game, file))) found.Add(file);
                if (found.Count > 0)
                    problems.Set("mt", false, "Sigue instalado Manual Transmission (" + string.Join(", ", found.ToArray()) + "). Sácalo de la carpeta del juego: baja los FPS y puede pisar los controles.");
                if (File.Exists(Path.Combine(game, "x360ce.ini")) || File.Exists(Path.Combine(game, "x360ce.exe")) || File.Exists(Path.Combine(game, "x360ce_x64.exe")))
                    problems.Set("x360ce", false, "x360ce sigue en la carpeta del juego: puede mandar controles duplicados. Quítalo de ahí.");
            }
            catch (Exception ex) { Log.Write("Comprobando otros mods: " + ex.Message); }

            try
            {
                if (Directory.GetFiles(scripts, "VolanteT150*.cs", SearchOption.AllDirectories).Length > 0)
                    problems.Set("viejo", true, "El mod antiguo VolanteT150.3.cs sigue en la carpeta scripts y se pisa con GWC. Bórralo.");
            }
            catch (Exception ex) { Log.Write("Buscando el mod antiguo: " + ex.Message); }
        }

        // ---------------------------------------------------------------- cada fotograma
        void Step()
        {
            long now = clock.ElapsedMilliseconds;
            if (startup == 0)
            {
                startup = 1;
                Load(now);
                Paint.Begin();
                if (splash.Active) splash.Tick(now, false);
                return;
            }
            if (startup == 1)
            {
                startup = 2;
                MaintainForce(now);
                if (!splash.Active && firstRun && !cfg.PantallaInicio && problems.List.Count > 0)
                {
                    splash.Seconds = cfg.DuracionInicio;
                    splash.Begin(now, false);
                }
            }

            float dt = Num.Clamp((now - lastTick) / 1000f, 0.001f, 0.1f);
            lastTick = now;
            fps += (1f / dt - fps) * 0.05f;
            Paint.Begin();
            ReadWheel(now);
            MaintainForce(now);

            bool up = false, down = false, left = false, right = false, enter = false, back = false, f10 = false, escape = false, space = false;
            while (keys.Count > 0)
            {
                Keys key = keys.Dequeue();
                if (key == Keys.Up) up = true;
                else if (key == Keys.Down) down = true;
                else if (key == Keys.Left) left = true;
                else if (key == Keys.Right) right = true;
                else if (key == Keys.Enter) enter = true;
                else if (key == Keys.Back) back = true;
                else if (key == Keys.Escape) escape = true;
                else if (key == Keys.Space) space = true;
                else if (key == Keys.F10) f10 = true;
            }

            if (splash.Active)
            {
                splash.Tick(now, NewlyPressed() != 0 || enter || back || escape || space);
                if (splash.Active)
                {
                    force.Update(0.2f * cfg.FuerzaGeneral / 100f, 0.1f, now);
                    return;
                }
                // Este fotograma se gasta en cerrarla: el botón con el que se salta no hace nada más
                blockPauseFrames = 15;
                repeater.Consume(current.PovDirection);
                IgnoreHeld();
                if (!welcomed) Welcome();
                return;
            }
            if (!welcomed) Welcome();

            // ---- abrir y cerrar el menú
            if (menu.Capturing != null)
            {
                if (f10) menu.Capturing = null;
                else CaptureButton(now);
            }
            else
            {
                bool ps = Pressed(cfg.BotonMenu);
                if (wizard.Active)
                {
                    if (ps || f10) { wizard.Cancel(); EndWizard(); }
                }
                else if (f10)
                {
                    if (menu.Visible) CloseMenu();
                    else OpenMenu();
                }
                else if (ps)
                {
                    if (!menu.Visible) OpenMenu();
                    else
                    {
                        menu.Back();
                        Paint.Sound("BACK");
                        if (!menu.Visible) MenuClosed();
                    }
                }
            }

            if (wizard.Active) RunWizard(now, right || enter, back || escape || left);
            else if (menu.Visible) RunMenu(now, up, down, left, right || enter, back || escape);

            // ---- conducir
            if (connected && !wizard.Active) Drive(dt);
            try { UpdateForce(now); }
            catch (Exception ex)
            {
                Log.Write(ex.ToString());
                force.Stop();
                forceTries = 8;
                problems.Set("fuerza", false, "La fuerza del volante ha fallado y la he apagado: " + ex.Message + ". Prueba Fuerza > Reiniciar.");
            }

            if (menu.Visible)
            {
                menu.Draw(now);
                DrawLive(580f, 40f, 260f);
            }
            else if (cfg.Datos && !wizard.Active) DrawLive(Paint.Width - 290f, 30f, 260f);

            if (blockPauseFrames > 0)
            {
                blockPauseFrames--;
                N.Call(N.DISABLE_CONTROL_ACTION, 0, 199, true);
                N.Call(N.DISABLE_CONTROL_ACTION, 0, 200, true);
            }

            if (menu.Dirty && (!menu.Visible || now - lastSave > 1500))
            {
                menu.Dirty = false;
                lastSave = now;
                cfg.Save(configFile);
            }
        }

        void Welcome()
        {
            welcomed = true;
            if (!cfg.Avisos) return;
            if (problems.List.Count > 0) Paint.Notify("~y~GWC:~s~ hay avisos. Míralos en el menú > Diagnóstico.");
            Paint.Notify("~b~GWC~s~ listo. Menú: botón ~y~PS~s~ o tecla ~y~F10~s~.");
        }

        // ---------------------------------------------------------------- volante
        void ReadWheel(long now)
        {
            WheelState state;
            bool ok = wheel.Read(now, out state);
            previous = ok && connected ? current : state;
            current = state;
            ignoredButtons &= current.Buttons;
            if (current.PovDirection != ignoredPov) ignoredPov = -1;
            if (!firstRead && ok == connected) return;
            firstRead = false;
            connected = ok;
            if (ok)
            {
                problems.Clear("volante");
                Log.Write("Volante conectado: " + wheel.ButtonCount + " botones, " + wheel.AxisCount + " ejes.");
                gasArmed = false;
                brakeArmed = false;
                nextForceTry = 0;
                forceTries = 0;
                if (welcomed && cfg.Avisos) Paint.Notify("~b~GWC:~s~ volante conectado.");
            }
            else
            {
                problems.Set("volante", true, "No se detecta el volante. Revisa el USB, el interruptor en PS3 y que esté instalado el driver de Thrustmaster.");
                force.Stop();
                if (welcomed && cfg.Avisos) Paint.Notify("~r~GWC:~s~ no detecto el volante.");
            }
        }

        int NewlyPressed()
        {
            uint fresh = current.Buttons & ~previous.Buttons;
            for (int i = 0; i < 32; i++)
                if ((fresh & (1u << i)) != 0) return i + 1;
            int direction = current.PovDirection;
            if (direction >= 0 && direction != previous.PovDirection) return 101 + direction;
            return 0;
        }

        bool Pressed(int code)
        {
            return current.Held(code) && !previous.Held(code);
        }

        // Lo que está pulsado ahora no hace nada en el juego hasta que se suelte
        void IgnoreHeld()
        {
            ignoredButtons = current.Buttons;
            ignoredPov = current.PovDirection;
        }

        // Botón de una acción del juego (no mientras se asigna, ni la cruceta con el menú abierto)
        bool Holding(int code)
        {
            if (code <= 0 || code == cfg.BotonMenu || menu.Capturing != null) return false;
            if (menu.Visible && code > 100) return false;
            if (code <= 32 && (ignoredButtons & (1u << (code - 1))) != 0) return false;
            if (code > 100 && ignoredPov == code - 101) return false;
            return current.Held(code);
        }

        float WheelAngle()
        {
            float angle = (current.Axis(cfg.EjeVolante) - cfg.Centro) / 32767.5f * (cfg.RotacionPanel / 2f);
            return cfg.InvertirVolante ? -angle : angle;
        }

        float Steering(float kmh, bool bike, float dt)
        {
            float raw = Num.Clamp(WheelAngle() / cfg.GiroTope, -1f, 1f);
            float amount = Math.Abs(raw);
            float dead = cfg.ZonaCentro / 100f;
            amount = amount <= dead ? 0f : (amount - dead) / (1f - dead);
            amount = (float)Math.Pow(amount, cfg.Curva);
            if (kmh > 50f) amount *= 1f - cfg.MenosGiroRapido / 100f * Num.Clamp01((kmh - 50f) / 100f);
            if (bike) amount = Math.Min(1f, amount * cfg.GiroMoto / 100f);
            float target = raw < 0f ? -amount : amount;
            if (cfg.Suavizado > 0f) target = lastSteer + (target - lastSteer) * (1f - (float)Math.Pow(cfg.Suavizado / 100f, dt * 60f));
            lastSteer = target;
            float size = Math.Abs(target);
            if (size < 0.003f) return 0f;
            float gameDead = cfg.ZonaJuego / 100f;
            return Math.Sign(target) * (gameDead + (1f - gameDead) * size);
        }

        // Posición de un pedal entre 0 (suelto) y 1 (a fondo), ya con sus ajustes
        float Pedal(int axis, float rest, float full, float dead, float top, float curve)
        {
            float range = full - rest;
            if (Math.Abs(range) < 1000f) return 0f;
            float low = dead / 100f, high = Math.Max(low + 0.05f, top / 100f);
            float value = Num.Clamp01(((current.Axis(axis) - rest) / range - low) / (high - low));
            return value <= 0f ? 0f : (float)Math.Pow(value, curve);
        }

        // Al conectar, Windows puede dar pedales "a medias" hasta que se mueven: no se usan hasta verlos sueltos
        bool Arm(ref bool armed, int axis, float rest, float full)
        {
            if (!armed && Math.Abs(full - rest) >= 1000f && Math.Abs((current.Axis(axis) - rest) / (full - rest)) < 0.12f) armed = true;
            return armed;
        }

        static void Send(int control, float value)
        {
            N.Call(N.SET_CONTROL_VALUE_NEXT_FRAME, 0, control, value);
        }

        // ---------------------------------------------------------------- conducción
        void Drive(float dt)
        {
            bool gasReady = Arm(ref gasArmed, cfg.EjeAcelerador, cfg.AcelReposo, cfg.AcelFondo);
            bool brakeReady = Arm(ref brakeArmed, cfg.EjeFreno, cfg.FrenoReposo, cfg.FrenoFondo);

            Ped me = Game.Player.Character;
            if (me == null) return;
            if (!me.IsInVehicle())
            {
                lastSteer = 0f;
                if (Holding(cfg.BotonCamara)) Send(0, 1f);
                if (Holding(cfg.BotonSalir)) Send(23, 1f);
                return;
            }
            Vehicle car = me.CurrentVehicle;
            if (car == null) return;
            if (cfg.SoloConductor)
            {
                Ped driver = car.Driver;
                if (driver == null || driver.Handle != me.Handle) return;
            }

            float steer = Steering(car.Speed * 3.6f, car.Model.IsBike, dt);
            if (steer != 0f) Send(59, steer);

            float gas = gasReady ? Pedal(cfg.EjeAcelerador, cfg.AcelReposo, cfg.AcelFondo, cfg.AcelZona, cfg.AcelTope, cfg.AcelCurva) : 0f;
            float brake = brakeReady ? Pedal(cfg.EjeFreno, cfg.FrenoReposo, cfg.FrenoFondo, cfg.FrenoZona, cfg.FrenoTope, cfg.FrenoCurva) : 0f;
            if (gas > 0f) Send(71, gas);
            if (brake > 0f) Send(72, brake);

            if (Holding(cfg.BotonFrenoMano)) Send(76, 1f);
            if (Holding(cfg.BotonClaxon)) Send(86, 1f);
            if (Holding(cfg.BotonCamara)) Send(0, 1f);
            if (Holding(cfg.BotonSalir)) Send(75, 1f);
            if (Holding(cfg.BotonRadioSig)) Send(81, 1f);
            if (Holding(cfg.BotonRadioAnt)) Send(82, 1f);
            if (Holding(cfg.BotonAtras)) Send(79, 1f);
            if (Holding(cfg.BotonFaros)) Send(74, 1f);

            if (car.Handle != indicatorVehicle)
            {
                indicatorVehicle = car.Handle;
                leftIndicator = false;
                rightIndicator = false;
            }
            if (Holding(cfg.BotonIntIzq) && !previous.Held(cfg.BotonIntIzq))
            {
                leftIndicator = !leftIndicator;
                N.Call(N.SET_VEHICLE_INDICATOR_LIGHTS, car.Handle, true, leftIndicator);
            }
            if (Holding(cfg.BotonIntDer) && !previous.Held(cfg.BotonIntDer))
            {
                rightIndicator = !rightIndicator;
                N.Call(N.SET_VEHICLE_INDICATOR_LIGHTS, car.Handle, false, rightIndicator);
            }
        }

        // ---------------------------------------------------------------- fuerza
        void MaintainForce(long now)
        {
            if (!cfg.Fuerza)
            {
                if (force.Ready) force.Stop();
                problems.Clear("fuerza");
                return;
            }
            if (!connected || force.Ready || now < nextForceTry || forceTries >= 8) return;
            forceTries++;
            nextForceTry = now + (forceTries < 4 ? 6000 : 30000); // cada intento puede costar un tirón
            string error;
            if (force.Start(ForceFeedback.GameWindow(), out error))
            {
                forceTries = 0;
                problems.Clear("fuerza");
            }
            else
            {
                problems.Set("fuerza", false, "Sin fuerza en el volante: " + error + ". Lo demás funciona. Para reintentar: menú > Fuerza > Reiniciar.");
            }
        }

        void UpdateForce(long now)
        {
            if (!force.Ready) return;
            if (wizard.Active)
            {
                force.Update(0f, 0f, now);
                return;
            }
            float master = cfg.FuerzaGeneral / 100f;
            float centering = cfg.CentradoParado / 100f, weight = cfg.PesoParado / 200f;

            Ped me = Game.Player.Character;
            Vehicle car = me != null && me.IsInVehicle() ? me.CurrentVehicle : null;
            if (car == null) lastVehicle = 0;
            else
            {
                float speed = car.Speed;
                float t = Num.Clamp01(speed * 3.6f / cfg.VelocidadFuerza);
                t = t * t * (3f - 2f * t);
                centering = (cfg.CentradoParado + (cfg.Centrado - cfg.CentradoParado) * t) / 100f;
                weight = (cfg.PesoParado + (cfg.Amortiguacion - cfg.PesoParado) * t) / 100f;
                if (car.IsInAir)
                {
                    centering *= 0.2f;
                    weight *= 0.5f;
                }
                // Golpes: un frenazo imposible para los frenos es un choque
                if (car.Handle == lastVehicle && now - lastSpeedTime < 150 && now >= nextShake)
                {
                    float drop = lastSpeed - speed;
                    if (drop > 6f || (drop > 2.5f && car.HasCollided))
                    {
                        force.Shake(Num.Clamp01(0.35f + drop / 20f) * cfg.Golpes / 100f * master, 220);
                        nextShake = now + 350;
                    }
                }
                lastVehicle = car.Handle;
                lastSpeed = speed;
                lastSpeedTime = now;
            }
            if (now < testUntil)
            {
                centering = 1f;
                weight = 0.3f;
            }
            force.Update(centering * master, weight * master, now);
        }

        // ---------------------------------------------------------------- menú y asistente
        void OpenMenu()
        {
            menu.Open();
            repeater.Consume(current.PovDirection);
            Paint.Sound("SELECT");
        }

        void CloseMenu()
        {
            menu.Close();
            MenuClosed();
            Paint.Sound("BACK");
        }

        void MenuClosed()
        {
            blockPauseFrames = 15; // para que el mismo toque no abra la pausa del juego
            IgnoreHeld();
        }

        void RunMenu(long now, bool up, bool down, bool left, bool right, bool back)
        {
            foreach (int control in MenuBlockedControls) N.Call(N.DISABLE_CONTROL_ACTION, 0, control, true);

            if (back)
            {
                menu.Back();
                Paint.Sound("BACK");
            }
            else if (menu.Capturing == null)
            {
                MenuKeys nav = new MenuKeys();
                nav.Up = up;
                nav.Down = down;
                nav.Left = left;
                nav.Right = right;
                int direction = connected ? current.PovDirection : -1;
                int fired = repeater.Update(direction, now);
                if (fired != 0 && !up && !down && !left && !right)
                {
                    nav.Up = direction == 0;
                    nav.Right = direction == 1;
                    nav.Down = direction == 2;
                    nav.Left = direction == 3;
                    nav.Repeated = fired == 2;
                }
                menu.Navigate(nav);
            }
            if (!menu.Visible) MenuClosed();
        }

        void CaptureButton(long now)
        {
            if (now - menu.CaptureSince > 10000)
            {
                menu.Capturing = null;
                return;
            }
            int code = NewlyPressed();
            if (code == 0) return;
            ButtonItem target = menu.Capturing;
            if (!target.Clearable && code > 100) return; // la cruceta no puede abrir el menú
            menu.Capturing = null;
            repeater.Consume(current.PovDirection);
            IgnoreHeld(); // el botón recién asignado no hace nada hasta soltarlo
            if (target.Clearable && code == cfg.BotonMenu) return; // PS cancela
            Unassign(code); // cada botón hace una sola cosa
            target.Set(code);
            menu.Dirty = true;
            menu.Flash(target.Label + ": " + ButtonItem.Name(code), now);
            Paint.Sound("SELECT");
        }

        void Unassign(int code)
        {
            if (cfg.BotonFrenoMano == code) cfg.BotonFrenoMano = 0;
            if (cfg.BotonClaxon == code) cfg.BotonClaxon = 0;
            if (cfg.BotonCamara == code) cfg.BotonCamara = 0;
            if (cfg.BotonSalir == code) cfg.BotonSalir = 0;
            if (cfg.BotonRadioSig == code) cfg.BotonRadioSig = 0;
            if (cfg.BotonRadioAnt == code) cfg.BotonRadioAnt = 0;
            if (cfg.BotonAtras == code) cfg.BotonAtras = 0;
            if (cfg.BotonFaros == code) cfg.BotonFaros = 0;
            if (cfg.BotonIntIzq == code) cfg.BotonIntIzq = 0;
            if (cfg.BotonIntDer == code) cfg.BotonIntDer = 0;
        }

        void StartWizard(long now)
        {
            menu.Close();
            reopenMenu = true;
            wizard.Start(now);
        }

        void EndWizard()
        {
            if (wizard.Failure != null) Paint.Notify("~y~GWC:~s~ " + wizard.Failure);
            if (reopenMenu) OpenMenu();
            reopenMenu = false;
        }

        void RunWizard(long now, bool ok, bool cancel)
        {
            N.Call(N.DISABLE_ALL_CONTROL_ACTIONS, 0);
            if (cancel || Pressed(104)) wizard.Cancel();
            else if (wizard.Update(current, connected, ok || Pressed(102), now)) ApplyCalibration();

            if (wizard.Active) wizard.Draw(connected);
            else
            {
                blockPauseFrames = 15;
                EndWizard();
            }
        }

        void ApplyCalibration()
        {
            cfg.EjeVolante = wizard.SteerAxis;
            cfg.InvertirVolante = wizard.SteerInverted;
            cfg.Centro = wizard.Center;
            cfg.EjeAcelerador = wizard.GasAxis;
            cfg.AcelReposo = wizard.GasRest;
            cfg.AcelFondo = wizard.GasFull;
            cfg.EjeFreno = wizard.BrakeAxis;
            cfg.FrenoReposo = wizard.BrakeRest;
            cfg.FrenoFondo = wizard.BrakeFull;
            cfg.Sanitize();
            cfg.Save(configFile);
            gasArmed = false;
            brakeArmed = false;
            Log.Write("Calibrado: volante " + cfg.EjeVolante + ", acelerador " + cfg.EjeAcelerador + ", freno " + cfg.EjeFreno);
        }

        // ---------------------------------------------------------------- panel en vivo
        void DrawLive(float x, float y, float w)
        {
            Paint.Rect(x, y, w, 176f, Paint.Panel);
            Paint.Rect(x, y, w, 3f, Paint.Accent);
            if (!connected)
            {
                Paint.Text("Volante no detectado", x + 12f, y + 14f, 0.34f, Paint.Red, 0, Paint.Left, 0f);
                return;
            }
            float angle = WheelAngle();
            float gas = Pedal(cfg.EjeAcelerador, cfg.AcelReposo, cfg.AcelFondo, cfg.AcelZona, cfg.AcelTope, cfg.AcelCurva);
            float brake = Pedal(cfg.EjeFreno, cfg.FrenoReposo, cfg.FrenoFondo, cfg.FrenoZona, cfg.FrenoTope, cfg.FrenoCurva);

            Paint.Text("Volante", x + 12f, y + 8f, 0.30f, Paint.White, 0, Paint.Left, 0f);
            Paint.Text(string.Format(CultureInfo.CurrentCulture, "{0:0}°", angle), x + w - 12f, y + 8f, 0.30f, Paint.White, 0, Paint.Right, 0f);
            Paint.Bar(x + 12f, y + 34f, w - 24f, 9f, angle / cfg.GiroTope, true, Paint.Accent);
            Paint.Text("Acelerador", x + 12f, y + 50f, 0.30f, Paint.White, 0, Paint.Left, 0f);
            Paint.Text(string.Format("{0:0} %", gas * 100f), x + w - 12f, y + 50f, 0.30f, Paint.White, 0, Paint.Right, 0f);
            Paint.Bar(x + 12f, y + 76f, w - 24f, 9f, gas, false, Paint.Green);
            Paint.Text("Freno", x + 12f, y + 92f, 0.30f, Paint.White, 0, Paint.Left, 0f);
            Paint.Text(string.Format("{0:0} %", brake * 100f), x + w - 12f, y + 92f, 0.30f, Paint.White, 0, Paint.Right, 0f);
            Paint.Bar(x + 12f, y + 118f, w - 24f, 9f, brake, false, Paint.Red);
            string status = (!gasArmed || !brakeArmed) ? "Pisa y suelta los pedales" : "Fuerza: " + (force.Ready ? "activa" : "no") + "    " + Math.Round(fps) + " FPS";
            Paint.Text(status, x + 12f, y + 142f, 0.29f, (!gasArmed || !brakeArmed) ? Paint.Amber : Paint.Gray, 0, Paint.Left, 0f);
        }

        // ---------------------------------------------------------------- definición del menú
        string HeldButtons()
        {
            StringBuilder text = new StringBuilder();
            for (int i = 1; i <= 32; i++)
                if (current.Held(i)) text.Append(i).Append(' ');
            string[] pov = { "arriba", "derecha", "abajo", "izquierda" };
            return "Botones: " + (text.Length == 0 ? "-" : text.ToString().Trim()) + "     Cruceta: " + (current.PovDirection < 0 ? "-" : pov[current.PovDirection]);
        }

        static List<string> Wrap(string text, int width)
        {
            List<string> lines = new List<string>();
            StringBuilder line = new StringBuilder();
            foreach (string word in text.Split(' '))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > width)
                {
                    lines.Add(line.ToString());
                    line.Length = 0;
                }
                if (line.Length > 0) line.Append(' ');
                line.Append(word);
            }
            if (line.Length > 0) lines.Add(line.ToString());
            return lines;
        }

        MenuItem Sub(string label, string help, MenuPage page, Func<string> value)
        {
            return new ActionItem(label, help, delegate { menu.Enter(page); }, value ?? delegate { return ">"; });
        }

        MenuItem BackItem()
        {
            return new ActionItem("< Volver", "Vuelve al menú anterior.", delegate { menu.Back(); }, null);
        }

        NumberItem Percent(string label, string help, Func<float> get, Action<float> set, float min, float max, float step)
        {
            return new NumberItem(label, help, get, set, min, max, step, step < 1f ? "{0:0.0} %" : "{0:0} %");
        }

        ButtonItem Assign(string label, Func<int> get, Action<int> set, bool clearable)
        {
            return new ButtonItem(label, clearable ? "Derecha: asignar un botón. Izquierda: quitarlo." : "Derecha: cambiar el botón que abre este menú. F10 siempre funciona.",
                get, set, clearable, delegate(ButtonItem item)
                {
                    menu.Capturing = item;
                    menu.CaptureSince = clock.ElapsedMilliseconds;
                });
        }

        void BuildMenu()
        {
            menu = new GwcMenu();
            MenuPage root = new MenuPage("Menú principal");
            MenuPage steering = new MenuPage("Dirección");
            MenuPage pedals = new MenuPage("Pedales");
            MenuPage strength = new MenuPage("Fuerza del volante");
            MenuPage buttons = new MenuPage("Botones");
            MenuPage screen = new MenuPage("Pantalla y avisos");
            MenuPage advanced = new MenuPage("Avanzado");
            MenuPage diagnosis = new MenuPage("Diagnóstico");
            menu.Root = root;

            root.Add(new ChoiceItem("Estilo de conducción", "Ajuste rápido de giro y fuerza. Arcade gira con poco; Simulador pide más volante.",
                delegate { return cfg.Estilo; }, delegate(int v) { cfg.ApplyStyle(v); },
                new int[] { 0, 1, 2, 3 }, new string[] { "Arcade", "Equilibrado", "Simulador", "Personalizado" }));
            root.Add(Sub("Dirección", "Cuánto hay que girar, curvas, zonas muertas y centro.", steering, null));
            root.Add(Sub("Pedales", "Sensibilidad del acelerador y del freno.", pedals, null));
            root.Add(Sub("Fuerza del volante", "El force feedback: centrado, dureza y golpes.", strength, null));
            root.Add(Sub("Botones", "Qué hace cada botón del volante.", buttons, null));
            root.Add(Sub("Pantalla y avisos", "Pantalla de inicio y datos en pantalla.", screen, null));
            root.Add(new ActionItem("Asistente de calibración", "Detecta solo tus ejes y pedales. Hazlo con el coche parado.",
                delegate { StartWizard(clock.ElapsedMilliseconds); }, delegate { return ">"; }));
            root.Add(Sub("Avanzado", "Ejes, valores en bruto y restaurar.", advanced, null));
            root.Add(Sub("Diagnóstico", "Estado del volante, la fuerza y errores.", diagnosis,
                delegate { return problems.List.Count == 0 ? "OK >" : problems.List.Count + (problems.List.Count == 1 ? " aviso >" : " avisos >"); }));
            root.Add(new ActionItem("Cerrar el menú", "También con PS o F10.", delegate { menu.Close(); }, null));

            // ---- dirección
            steering.Add(BackItem());
            steering.Add(new NumberItem("Giro para girar a tope", "Grados hacia cada lado para llevar las ruedas al máximo. Menos = más sensible.",
                delegate { return cfg.GiroTope; }, delegate(float v) { cfg.GiroTope = v; cfg.Estilo = 3; }, 45f, 450f, 5f, "{0:0}°"));
            steering.Add(new ActionItem("Usar la posición actual como tope", "Gira el volante hasta donde quieras que sea el tope y pulsa derecha.",
                delegate
                {
                    float angle = Math.Abs(WheelAngle());
                    if (!connected || angle < 45f) menu.Flash("Gira un poco más el volante (mínimo 45°).", clock.ElapsedMilliseconds);
                    else
                    {
                        cfg.GiroTope = Num.Clamp((float)Math.Round(angle / 5f) * 5f, 45f, 450f);
                        cfg.Estilo = 3;
                        menu.Flash("Ahora el tope está a " + cfg.GiroTope + "° por lado.", clock.ElapsedMilliseconds);
                    }
                }, null));
            steering.Add(new ChoiceItem("Rotación en Thrustmaster", "Pon los mismos grados que tengas en el panel de Thrustmaster (lo ideal: 900°).",
                delegate { return cfg.RotacionPanel; }, delegate(int v) { cfg.RotacionPanel = v; },
                new int[] { 270, 360, 450, 540, 720, 900, 1080 }, new string[] { "270°", "360°", "450°", "540°", "720°", "900°", "1080°" }));
            steering.Add(new NumberItem("Curva de dirección", "1,00 = lineal. Más alto = más suave cerca del centro.",
                delegate { return cfg.Curva; }, delegate(float v) { cfg.Curva = v; cfg.Estilo = 3; }, 0.5f, 3f, 0.05f, "{0:0.00}"));
            steering.Add(Percent("Zona muerta central", "Margen en el centro sin respuesta. Súbelo si el coche hace eses solo.",
                delegate { return cfg.ZonaCentro; }, delegate(float v) { cfg.ZonaCentro = v; }, 0f, 15f, 0.5f));
            steering.Add(Percent("Compensar zona muerta de GTA", "GTA ignora movimientos pequeños. Bájalo si al enderezar da tirones.",
                delegate { return cfg.ZonaJuego; }, delegate(float v) { cfg.ZonaJuego = v; }, 0f, 30f, 1f));
            steering.Add(Percent("Menos giro a alta velocidad", "A partir de 50 km/h gira menos, para no volcar en la autopista.",
                delegate { return cfg.MenosGiroRapido; }, delegate(float v) { cfg.MenosGiroRapido = v; cfg.Estilo = 3; }, 0f, 80f, 5f));
            steering.Add(Percent("Suavizado", "Filtra movimientos bruscos. Más = más suave, pero responde más tarde.",
                delegate { return cfg.Suavizado; }, delegate(float v) { cfg.Suavizado = v; }, 0f, 90f, 5f));
            steering.Add(Percent("Giro en motos", "Multiplica el giro cuando vas en moto o bici.",
                delegate { return cfg.GiroMoto; }, delegate(float v) { cfg.GiroMoto = v; }, 50f, 200f, 10f));
            steering.Add(new ToggleItem("Invertir volante", "Si giras a la derecha y el coche va a la izquierda.",
                delegate { return cfg.InvertirVolante; }, delegate(bool v) { cfg.InvertirVolante = v; }));
            steering.Add(new ActionItem("Fijar el centro", "Pon el volante recto y pulsa derecha. Arregla que un lado pida más giro que otro.",
                delegate
                {
                    if (!connected) return;
                    cfg.Centro = current.Axis(cfg.EjeVolante);
                    menu.Flash("Centro guardado.", clock.ElapsedMilliseconds);
                },
                delegate { return string.Format(CultureInfo.CurrentCulture, "{0:0.0}°", (cfg.Centro - 32767.5f) / 32767.5f * (cfg.RotacionPanel / 2f)); }));

            // ---- pedales
            pedals.Add(BackItem());
            pedals.Add(Percent("Acelerador: zona muerta", "Recorrido inicial del acelerador que no hace nada.",
                delegate { return cfg.AcelZona; }, delegate(float v) { cfg.AcelZona = v; }, 0f, 40f, 1f));
            pedals.Add(Percent("Acelerador: a fondo al", "A partir de este recorrido ya cuenta como pisado a fondo.",
                delegate { return cfg.AcelTope; }, delegate(float v) { cfg.AcelTope = v; }, 40f, 100f, 1f));
            pedals.Add(new NumberItem("Acelerador: curva", "1,0 = lineal. Más alto = más fino al principio del pedal.",
                delegate { return cfg.AcelCurva; }, delegate(float v) { cfg.AcelCurva = v; }, 0.5f, 3f, 0.1f, "{0:0.0}"));
            pedals.Add(Percent("Freno: zona muerta", "Recorrido inicial del freno que no hace nada.",
                delegate { return cfg.FrenoZona; }, delegate(float v) { cfg.FrenoZona = v; }, 0f, 40f, 1f));
            pedals.Add(Percent("Freno: a fondo al", "Bájalo si te cuesta llegar a frenar a tope.",
                delegate { return cfg.FrenoTope; }, delegate(float v) { cfg.FrenoTope = v; }, 40f, 100f, 1f));
            pedals.Add(new NumberItem("Freno: curva", "1,0 = lineal. Más alto = más fino al principio del pedal.",
                delegate { return cfg.FrenoCurva; }, delegate(float v) { cfg.FrenoCurva = v; }, 0.5f, 3f, 0.1f, "{0:0.0}"));
            pedals.Add(new ActionItem("Invertir acelerador", "Si acelera sin pisar y se para al pisar.",
                delegate
                {
                    float t = cfg.AcelReposo; cfg.AcelReposo = cfg.AcelFondo; cfg.AcelFondo = t;
                    gasArmed = false;
                    menu.Flash("Acelerador invertido. Písalo y suéltalo.", clock.ElapsedMilliseconds);
                }, null));
            pedals.Add(new ActionItem("Invertir freno", "Si frena sin pisar y deja de frenar al pisar.",
                delegate
                {
                    float t = cfg.FrenoReposo; cfg.FrenoReposo = cfg.FrenoFondo; cfg.FrenoFondo = t;
                    brakeArmed = false;
                    menu.Flash("Freno invertido. Písalo y suéltalo.", clock.ElapsedMilliseconds);
                }, null));

            // ---- fuerza
            strength.Add(BackItem());
            strength.Add(new InfoItem(delegate { return "Estado: " + (!cfg.Fuerza ? "desactivada" : (force.Ready ? "activa" : "no disponible (mira Diagnóstico)")); }));
            strength.Add(new ToggleItem("Fuerza en el volante", "Activa o desactiva el force feedback de GWC.",
                delegate { return cfg.Fuerza; }, delegate(bool v) { cfg.Fuerza = v; forceTries = 0; nextForceTry = 0; }));
            strength.Add(Percent("Intensidad general", "Sube o baja todas las fuerzas a la vez.",
                delegate { return cfg.FuerzaGeneral; }, delegate(float v) { cfg.FuerzaGeneral = v; }, 0f, 100f, 5f));
            strength.Add(Percent("Centrado en marcha", "Cuánto tira el volante hacia el centro cuando vas rápido.",
                delegate { return cfg.Centrado; }, delegate(float v) { cfg.Centrado = v; cfg.Estilo = 3; }, 0f, 100f, 5f));
            strength.Add(Percent("Centrado en parado", "Cuánto tira hacia el centro con el coche quieto.",
                delegate { return cfg.CentradoParado; }, delegate(float v) { cfg.CentradoParado = v; cfg.Estilo = 3; }, 0f, 100f, 5f));
            strength.Add(new NumberItem("Velocidad de fuerza máxima", "A esta velocidad el centrado llega a su máximo.",
                delegate { return cfg.VelocidadFuerza; }, delegate(float v) { cfg.VelocidadFuerza = v; }, 20f, 250f, 10f, "{0:0} km/h"));
            strength.Add(Percent("Amortiguación en marcha", "Resistencia al mover el volante. Quita temblores y vaivenes.",
                delegate { return cfg.Amortiguacion; }, delegate(float v) { cfg.Amortiguacion = v; cfg.Estilo = 3; }, 0f, 100f, 5f));
            strength.Add(Percent("Dureza en parado", "Lo que pesa el volante al girarlo con el coche quieto.",
                delegate { return cfg.PesoParado; }, delegate(float v) { cfg.PesoParado = v; cfg.Estilo = 3; }, 0f, 100f, 5f));
            strength.Add(Percent("Golpes y choques", "Fuerza de la sacudida al chocar.",
                delegate { return cfg.Golpes; }, delegate(float v) { cfg.Golpes = v; }, 0f, 100f, 5f));
            strength.Add(new ActionItem("Probar la fuerza", "Durante 3 segundos tira al centro y da una sacudida.",
                delegate
                {
                    if (!force.Ready) { menu.Flash("La fuerza no está activa. Mira Diagnóstico.", clock.ElapsedMilliseconds); return; }
                    testUntil = clock.ElapsedMilliseconds + 3000;
                    force.Shake(cfg.FuerzaGeneral / 100f * cfg.Golpes / 100f, 400);
                    menu.Flash("Gira el volante: tiene que tirar hacia el centro.", clock.ElapsedMilliseconds);
                }, null));
            strength.Add(new ActionItem("Reiniciar la fuerza", "Úsalo si la fuerza se ha quedado sin responder.",
                delegate
                {
                    force.Stop();
                    forceTries = 0;
                    nextForceTry = 0;
                    menu.Flash("Reiniciando la fuerza...", clock.ElapsedMilliseconds);
                }, null));

            // ---- botones
            buttons.Add(BackItem());
            buttons.Add(Assign("Abrir este menú", delegate { return cfg.BotonMenu; }, delegate(int v) { cfg.BotonMenu = v; }, false));
            buttons.Add(Assign("Freno de mano", delegate { return cfg.BotonFrenoMano; }, delegate(int v) { cfg.BotonFrenoMano = v; }, true));
            buttons.Add(Assign("Claxon", delegate { return cfg.BotonClaxon; }, delegate(int v) { cfg.BotonClaxon = v; }, true));
            buttons.Add(Assign("Cambiar cámara", delegate { return cfg.BotonCamara; }, delegate(int v) { cfg.BotonCamara = v; }, true));
            buttons.Add(Assign("Subir / bajar del vehículo", delegate { return cfg.BotonSalir; }, delegate(int v) { cfg.BotonSalir = v; }, true));
            buttons.Add(Assign("Mirar atrás", delegate { return cfg.BotonAtras; }, delegate(int v) { cfg.BotonAtras = v; }, true));
            buttons.Add(Assign("Emisora siguiente", delegate { return cfg.BotonRadioSig; }, delegate(int v) { cfg.BotonRadioSig = v; }, true));
            buttons.Add(Assign("Emisora anterior", delegate { return cfg.BotonRadioAnt; }, delegate(int v) { cfg.BotonRadioAnt = v; }, true));
            buttons.Add(Assign("Faros", delegate { return cfg.BotonFaros; }, delegate(int v) { cfg.BotonFaros = v; }, true));
            buttons.Add(Assign("Intermitente izquierdo", delegate { return cfg.BotonIntIzq; }, delegate(int v) { cfg.BotonIntIzq = v; }, true));
            buttons.Add(Assign("Intermitente derecho", delegate { return cfg.BotonIntDer; }, delegate(int v) { cfg.BotonIntDer = v; }, true));

            // ---- pantalla
            screen.Add(BackItem());
            screen.Add(new ToggleItem("Pantalla de inicio", "La pantalla de GWC al arrancar. Si hay errores sale igualmente.",
                delegate { return cfg.PantallaInicio; }, delegate(bool v) { cfg.PantallaInicio = v; }));
            screen.Add(new NumberItem("Duración de la pantalla", "Segundos que se queda al terminar de cargar.",
                delegate { return cfg.DuracionInicio; }, delegate(float v) { cfg.DuracionInicio = v; }, 3f, 20f, 1f, "{0:0} s"));
            screen.Add(new ActionItem("Ver la pantalla de inicio", "La muestra ahora mismo.",
                delegate
                {
                    menu.Close();
                    splash.Seconds = cfg.DuracionInicio;
                    splash.Begin(clock.ElapsedMilliseconds, true);
                }, null));
            screen.Add(new ToggleItem("Datos en pantalla", "Volante, pedales y FPS mientras juegas.",
                delegate { return cfg.Datos; }, delegate(bool v) { cfg.Datos = v; }));
            screen.Add(new ToggleItem("Avisos de GWC", "Mensajes encima del minimapa (volante desconectado, etc.).",
                delegate { return cfg.Avisos; }, delegate(bool v) { cfg.Avisos = v; }));

            // ---- avanzado
            int[] axisValues = { 0, 1, 2, 3, 4, 5 };
            advanced.Add(BackItem());
            advanced.Add(new ChoiceItem("Eje del volante", "Eje que mueve el volante (mejor usa el asistente).",
                delegate { return cfg.EjeVolante; }, delegate(int v) { cfg.EjeVolante = v; cfg.Centro = 32767.5f; }, axisValues, Calibrator.AxisNames));
            advanced.Add(new ChoiceItem("Eje del acelerador", "Eje del pedal derecho.",
                delegate { return cfg.EjeAcelerador; }, delegate(int v) { cfg.EjeAcelerador = v; gasArmed = false; }, axisValues, Calibrator.AxisNames));
            advanced.Add(new ChoiceItem("Eje del freno", "Eje del pedal izquierdo.",
                delegate { return cfg.EjeFreno; }, delegate(int v) { cfg.EjeFreno = v; brakeArmed = false; }, axisValues, Calibrator.AxisNames));
            advanced.Add(new ToggleItem("Solo cuando conduzco", "Si vas de copiloto, el volante no hace nada.",
                delegate { return cfg.SoloConductor; }, delegate(bool v) { cfg.SoloConductor = v; }));
            advanced.Add(new InfoItem(delegate { return "X " + current.X + "    Y " + current.Y + "    Z " + current.Z; }));
            advanced.Add(new InfoItem(delegate { return "R " + current.R + "    U " + current.U + "    V " + current.V; }));
            advanced.Add(new InfoItem(delegate { return HeldButtons(); }));
            advanced.Add(new ActionItem("Restaurar ajustes de fábrica", "Borra todos tus cambios. Pide confirmación.",
                delegate
                {
                    long now = clock.ElapsedMilliseconds;
                    if (now > confirmResetUntil)
                    {
                        confirmResetUntil = now + 4000;
                        menu.Flash("Pulsa derecha otra vez para borrar tus ajustes.", now);
                        return;
                    }
                    confirmResetUntil = 0;
                    cfg = new Config();
                    gasArmed = false;
                    brakeArmed = false;
                    forceTries = 0;
                    nextForceTry = 0;
                    menu.Flash("Ajustes de fábrica restaurados.", now);
                }, null));

            // ---- diagnóstico (se rehace cada vez)
            diagnosis.Refresh = delegate(MenuPage page)
            {
                page.Items.Clear();
                page.Add(BackItem());
                page.Add(new InfoItem("GWC " + Version + " · Grand Wheel Control · Lavarey", true));
                page.Add(new InfoItem(connected ? "Volante: conectado, " + wheel.ButtonCount + " botones" : "Volante: no detectado", true));
                page.Add(new InfoItem("Fuerza: " + (!cfg.Fuerza ? "desactivada" : (force.Ready ? "activa" : "no disponible")), true));
                Size size = GTA.UI.Screen.Resolution;
                page.Add(new InfoItem("Pantalla: " + size.Width + " x " + size.Height + "    " + Math.Round(fps) + " FPS", true));
                if (problems.List.Count == 0) page.Add(new InfoItem("Sin errores.", true));
                foreach (Problem p in problems.List)
                {
                    List<string> lines = Wrap(p.Text, 56);
                    for (int i = 0; i < lines.Count; i++) page.Add(new InfoItem((i == 0 ? "- " : "  ") + lines[i], true));
                }
                page.Add(new InfoItem("Registro: scripts\\GWC\\GWC.log", true));
                foreach (MenuItem item in page.Items)
                    if (item is InfoItem) item.Help = "Si algo falla, manda una foto de esta pantalla o el archivo GWC.log.";
            };
        }
    }
}
