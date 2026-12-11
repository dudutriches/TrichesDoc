using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace TrichesDoc.Janelas
{
    internal static class TemaDasJanelas
    {
        private const string Chave = @"HKEY_CURRENT_USER\Software\Triches Engenharia\TrichesDoc";
        private const int CorDoSistema = unchecked((int)0xFFFFFFFF);

        internal static bool Escuro
        {
            get => !Equals(Registry.GetValue(Chave, "TemaEscuro", 1), 0);
            set => Registry.SetValue(Chave, "TemaEscuro", value ? 1 : 0, RegistryValueKind.DWord);
        }

        internal static void AplicarNaBarra(Window janela, bool escuro)
        {
            IntPtr hwnd = new WindowInteropHelper(janela).Handle;
            if (hwnd == IntPtr.Zero) return;
            DefinirAtributo(hwnd, 20, escuro ? 1 : 0);                         // DWMWA_USE_IMMERSIVE_DARK_MODE
            DefinirAtributo(hwnd, 34, escuro ? 0x002A2A2A : CorDoSistema);    // DWMWA_BORDER_COLOR
            DefinirAtributo(hwnd, 35, escuro ? 0x00141414 : CorDoSistema);    // DWMWA_CAPTION_COLOR
            DefinirAtributo(hwnd, 36, escuro ? 0x00E6E6E6 : CorDoSistema);    // DWMWA_TEXT_COLOR
        }

        // Versões antigas do Windows ignoram atributos de cor que ainda não suportam.
        private static void DefinirAtributo(IntPtr hwnd, int atributo, int valor) =>
            DwmSetWindowAttribute(hwnd, atributo, ref valor, sizeof(int));

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);
    }
}
