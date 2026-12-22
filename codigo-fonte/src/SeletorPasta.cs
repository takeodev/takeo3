// Take3 - janela "Selecionar pasta" do Windows (a mesma do Explorer), aberta pelo painel.
// Criado por Takeo.
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
// Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde

namespace Take3
{
    internal static class SeletorPasta
    {
        /// <summary>Abre o seletor na frente do navegador. Devolve "" se cancelado. Deve rodar na thread da interface (STA).</summary>
        public static string Escolher(string titulo, string inicial)
        {
            using (var dono = new Form())
            {
                dono.ShowInTaskbar = false;
                dono.FormBorderStyle = FormBorderStyle.None;
                dono.StartPosition = FormStartPosition.Manual;
                dono.Size = new Size(1, 1);
                Rectangle area = Screen.PrimaryScreen.WorkingArea;
                dono.Location = new Point(area.Left + area.Width / 2 - 300, area.Top + area.Height / 2 - 250);
                dono.Opacity = 0;
                dono.TopMost = true;
                dono.Show();
                dono.Activate();
                try { return Moderno(dono.Handle, titulo, inicial); }
                catch
                {
                    using (var d = new FolderBrowserDialog())
                    {
                        d.Description = titulo;
                        d.ShowNewFolderButton = false;
                        if (Directory.Exists(inicial)) d.SelectedPath = inicial;
                        return d.ShowDialog(dono) == DialogResult.OK ? d.SelectedPath : "";
                    }
                }
            }
        }

        static string Moderno(IntPtr dono, string titulo, string inicial)
        {
            var dlg = (IFileOpenDialog)new FileOpenDialogRcw();
            try
            {
                uint op;
                dlg.GetOptions(out op);
                dlg.SetOptions(op | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM | FOS_NOCHANGEDIR | FOS_PATHMUSTEXIST);
                dlg.SetTitle(titulo);
                string pasta = inicial;
                while (!string.IsNullOrEmpty(pasta) && !Directory.Exists(pasta)) pasta = Path.GetDirectoryName(pasta);
                if (!string.IsNullOrEmpty(pasta))
                {
                    IShellItem item;
                    Guid iid = typeof(IShellItem).GUID;
                    if (SHCreateItemFromParsingName(pasta, IntPtr.Zero, ref iid, out item) == 0) dlg.SetFolder(item);
                }
                int hr = dlg.Show(dono);
                if (hr != 0) return "";
                IShellItem res;
                dlg.GetResult(out res);
                string caminho;
                res.GetDisplayName(SIGDN_FILESYSPATH, out caminho);
                return caminho ?? "";
            }
            finally { Marshal.ReleaseComObject(dlg); }
        }

        const uint FOS_NOCHANGEDIR = 0x8, FOS_PICKFOLDERS = 0x20, FOS_FORCEFILESYSTEM = 0x40, FOS_PATHMUSTEXIST = 0x800;
        const uint SIGDN_FILESYSPATH = 0x80058000;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, out IShellItem item);

        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        class FileOpenDialogRcw { }

        [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint c, IntPtr spec);
            void SetFileTypeIndex(uint i);
            void GetFileTypeIndex(out uint i);
            void Advise(IntPtr pfde, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint fos);
            void GetOptions(out uint fos);
            void SetDefaultFolder(IShellItem psi);
            void SetFolder(IShellItem psi);
            void GetFolder(out IShellItem psi);
            void GetCurrentSelection(out IShellItem psi);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem psi);
            void AddPlace(IShellItem psi, int fdap);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string ext);
            void Close(int hr);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr filter);
            void GetResults(out IntPtr ppenum);
            void GetSelectedItems(out IntPtr ppsai);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
            void GetParent(out IShellItem psi);
            void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string name);
            void GetAttributes(uint mask, out uint attribs);
            void Compare(IShellItem psi, uint hint, out int order);
        }
    }
}
// Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
