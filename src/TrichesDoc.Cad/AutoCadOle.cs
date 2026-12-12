using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Interop;
using Autodesk.AutoCAD.Interop.Common;

namespace TrichesDoc.Cad
{
    internal sealed class AutoCadOle : IDisposable
    {
        private readonly string arquivoSessao;
        private IAcadApplication acad;
        private IAcadDocuments documentos;
        private Process processoCad;
        private SafeFileHandle grupo;
        private bool propria;

        internal AutoCadOle(string arquivoSessao) => this.arquivoSessao = arquivoSessao;

        // Depois de uma falha ao iniciar a sessão ou fechar um documento, o próximo
        // pedido precisa de outra sessão. Uma falha de conteúdo isolada não exige isso.
        internal bool Reiniciar { get; private set; }

        // O Core Console grava a geometria do OLE, mas perde sua apresentação bitmap.
        // Só abrir a aplicação desktop no primeiro desenho que realmente possui imagens.
        internal void GravarEConferir(string dxf, string dwg, string dxfConferencia, DwgVersion versao,
            IEnumerable<string> imagens = null)
        {
            var formato = Formato(versao);
            if (documentos == null)
            {
                Reiniciar = true;
                AbrirSessao();
                Reiniciar = false;
            }
            try
            {
                SalvarComo(dxf, dwg, formato, imagens);
                // Uma nova abertura lê os bytes realmente gravados pelo host desktop.
                SalvarComo(dwg, dxfConferencia, AcSaveAsType.ac2018_dxf);
            }
            catch
            {
                try { Reiniciar = Reiniciar || processoCad.HasExited || acad.HWND == 0; }
                catch (Exception) { Reiniciar = true; }
                throw;
            }
        }

        private void AbrirSessao()
        {
            var existentes = new HashSet<int>();
            foreach (var processo in Process.GetProcessesByName("acad"))
                using (processo) existentes.Add(processo.Id);

            var tipo = Type.GetTypeFromProgID("AutoCAD.Application.24.2", true);
            var inicio = DateTime.UtcNow;
            acad = (IAcadApplication)Activator.CreateInstance(tipo);
            uint pid = 0;
            try
            {
                long hwnd = 0;
                Esperar(() => (hwnd = acad.HWND) != 0);
                GetWindowThreadProcessId(new IntPtr(hwnd), out pid);
                if (pid == 0 || existentes.Contains((int)pid))
                    throw new InvalidOperationException("O AutoCAD não disponibilizou uma sessão independente para gravar o OLE.");
                processoCad = Process.GetProcessById((int)pid);
                // Manter o handle aberto impede o Windows de reutilizar o PID durante a checagem.
                var handle = processoCad.Handle;
                var criacao = processoCad.StartTime.ToUniversalTime();
                GetWindowThreadProcessId(new IntPtr(hwnd), out uint confirmado);
                if (confirmado != pid || criacao < inicio.AddSeconds(-2) ||
                    !string.Equals(processoCad.ProcessName, "acad", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("A sessão gráfica do AutoCAD não pertence a esta exportação.");
                propria = true;
                grupo = GrupoProcessoCad.TentarAssociar(processoCad);
                if (grupo == null)
                {
                    // Alguns ambientes já impõem um grupo de processos incompatível.
                    // O processo pai poderá encerrar este PID verificando também a hora de criação.
                    string tmp = arquivoSessao + ".tmp";
                    try
                    {
                        File.WriteAllLines(tmp, new[] { pid.ToString(CultureInfo.InvariantCulture),
                            criacao.ToFileTimeUtc().ToString(CultureInfo.InvariantCulture) });
                        if (File.Exists(arquivoSessao)) File.Replace(tmp, arquivoSessao, null);
                        else File.Move(tmp, arquivoSessao);
                    }
                    finally { LimpezaTemporaria.Arquivo(tmp); }
                }
                Aguardar(() => { acad.Visible = false; return true; });
                IAcadState estado = Aguardar(() => (IAcadState)acad.GetAcadState());
                try { Esperar(() => estado.IsQuiescent); }
                finally { Marshal.FinalReleaseComObject(estado); }
                documentos = Aguardar(() => (IAcadDocuments)acad.Documents);
            }
            catch
            {
                if (!propria && acad != null && ((pid != 0 && !existentes.Contains((int)pid)) || (pid == 0 && existentes.Count == 0)))
                {
                    try { acad.Quit(); } catch (Exception) { }
                    if (processoCad != null)
                    {
                        try
                        {
                            if (!processoCad.WaitForExit(3000) &&
                                string.Equals(processoCad.ProcessName, "acad", StringComparison.OrdinalIgnoreCase))
                            {
                                processoCad.Kill();
                                processoCad.WaitForExit(5000);
                            }
                        }
                        catch (Exception) { }
                    }
                }
                throw;
            }
        }

        public void Dispose()
        {
            bool processoEncerrado = processoCad == null;
            try
            {
                if (documentos != null) Marshal.FinalReleaseComObject(documentos);
                if (propria && processoCad != null && !processoCad.HasExited)
                    Aguardar(() => { acad.Quit(); return true; });
            }
            catch (Exception ex) { Console.Error.WriteLine("Falha ao encerrar a sessão do Plotter. " + ex); }
            finally
            {
                try
                {
                    if (acad != null) Marshal.FinalReleaseComObject(acad);
                    if (propria && processoCad != null)
                    {
                        processoEncerrado = processoCad.WaitForExit(3000);
                        if (!processoEncerrado && grupo == null)
                        {
                            processoCad.Kill();
                            processoEncerrado = processoCad.WaitForExit(5000);
                        }
                    }
                }
                catch (Exception ex) { Console.Error.WriteLine("Falha ao liberar a sessão do Plotter. " + ex); }
                finally
                {
                    grupo?.Dispose();
                    processoCad?.Dispose();
                    if (processoEncerrado) LimpezaTemporaria.Arquivo(arquivoSessao);
                }
            }
        }

        private void SalvarComo(string origem, string destino, AcSaveAsType formato,
            IEnumerable<string> imagens = null)
        {
            IAcadDocument doc = Aguardar(() => (IAcadDocument)documentos.Open(origem, true));
            bool gravado = false;
            try
            {
                foreach (string handle in imagens ?? Array.Empty<string>())
                {
                    var ole = Aguardar(() => (IAcadOle)doc.HandleToObject(handle));
                    try { Aguardar(() => { ole.OlePlotQuality = AcOlePlotQuality.acOPQHighGraphics; return true; }); }
                    finally { Marshal.FinalReleaseComObject(ole); }
                }
                Aguardar(() => { doc.SaveAs(destino, formato); return true; });
                if (!File.Exists(destino) || new FileInfo(destino).Length == 0)
                    throw new IOException("O AutoCAD não gravou " + Path.GetFileName(destino));
                gravado = true;
            }
            finally
            {
                try { Aguardar(() => { doc.Close(false); return true; }); }
                catch (Exception ex)
                {
                    Reiniciar = true;
                    if (gravado) throw;
                    // Se SaveAs também falhou, preservar o erro de gravação no recibo.
                    Console.Error.WriteLine("Falha ao fechar o desenho do Plotter. " + ex);
                }
                finally { Marshal.FinalReleaseComObject(doc); }
            }
        }

        // O AutoCAD pode recusar chamadas COM durante a inicialização ou regeneração.
        private static void Esperar(Func<bool> pronto)
        {
            var relogio = Stopwatch.StartNew();
            while (!Aguardar(pronto))
            {
                if (relogio.Elapsed >= TimeSpan.FromSeconds(60))
                    throw new TimeoutException("O AutoCAD não ficou disponível para gravar o OLE.");
                Thread.Sleep(250);
            }
        }

        private static T Aguardar<T>(Func<T> chamada)
        {
            var relogio = Stopwatch.StartNew();
            while (true)
            {
                try { return chamada(); }
                catch (COMException ex) when ((ex.HResult == unchecked((int)0x80010001) ||
                    ex.HResult == unchecked((int)0x8001010A)) && relogio.Elapsed < TimeSpan.FromSeconds(45))
                {
                    Thread.Sleep(250);
                }
            }
        }

        private static AcSaveAsType Formato(DwgVersion versao)
        {
            switch (versao)
            {
                case DwgVersion.AC1015: return AcSaveAsType.ac2000_dwg;
                case DwgVersion.AC1800a:
                case DwgVersion.AC1800: return AcSaveAsType.ac2004_dwg;
                case DwgVersion.AC1021: return AcSaveAsType.ac2007_dwg;
                case DwgVersion.AC1024: return AcSaveAsType.ac2010_dwg;
                case DwgVersion.AC1027: return AcSaveAsType.ac2013_dwg;
                case DwgVersion.AC1032: return AcSaveAsType.ac2018_dwg;
                default: throw new InvalidDataException("Versão DWG sem suporte à conversão OLE: " + versao);
            }
        }

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    }
}
