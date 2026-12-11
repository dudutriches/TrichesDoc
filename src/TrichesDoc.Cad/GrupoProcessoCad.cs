using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace TrichesDoc.Cad
{
    internal static class GrupoProcessoCad
    {
        // O handle fica apenas no Core Console. Se ele cair, o kernel fecha o grupo e
        // encerra o servidor COM identificado, mesmo quando SaveAs estiver bloqueado.
        internal static SafeFileHandle TentarAssociar(Process processo)
        {
            var grupo = CreateJobObject(IntPtr.Zero, null);
            var limites = new LimitesEstendidos
            {
                Basicos = new LimitesBasicos { Flags = 0x2000 } // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            };
            if (!grupo.IsInvalid &&
                SetInformationJobObject(grupo, 9, ref limites, (uint)Marshal.SizeOf(typeof(LimitesEstendidos))) &&
                AssignProcessToJobObject(grupo, processo.Handle))
                return grupo;
            grupo.Dispose();
            return null;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LimitesBasicos
        {
            public long TempoProcesso, TempoGrupo;
            public uint Flags;
            public UIntPtr MemoriaMinima, MemoriaMaxima;
            public uint MaximoProcessos;
            public UIntPtr Afinidade;
            public uint Prioridade, Escalonamento;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LimitesEstendidos
        {
            public LimitesBasicos Basicos;
            public ulong OperacoesLeitura, OperacoesEscrita, OutrasOperacoes;
            public ulong BytesLidos, BytesGravados, OutrosBytes;
            public UIntPtr LimiteProcesso, LimiteGrupo, PicoProcesso, PicoGrupo;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateJobObject(IntPtr atributos, string nome);
        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(SafeFileHandle grupo, int classe,
            ref LimitesEstendidos limites, uint tamanho);
        [DllImport("kernel32.dll")]
        private static extern bool AssignProcessToJobObject(SafeFileHandle grupo, IntPtr processo);
    }
}
