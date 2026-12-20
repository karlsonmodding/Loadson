using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Launcher
{
    public static class KeyBinds
    {
        public static void Load()
        {
            if (!PlayerPrefs.HasKey("LoadsonInputManager"))
            {
                LoadDefaults();
                Save();
            }
            using (var ms = new MemoryStream(Convert.FromBase64String(PlayerPrefs.GetString("LoadsonInputManager"))))
            using (var br = new BinaryReader(ms))
            {
                Horizontal_Left = new KeyCode[] { (KeyCode)br.ReadUInt16(), (KeyCode)br.ReadUInt16() };
                Horizontal_Right = new KeyCode[] { (KeyCode)br.ReadUInt16(), (KeyCode)br.ReadUInt16() };
                Vertical_Forward = new KeyCode[] { (KeyCode)br.ReadUInt16(), (KeyCode)br.ReadUInt16() };
                Vertical_Back = new KeyCode[] { (KeyCode)br.ReadUInt16(), (KeyCode)br.ReadUInt16() };
                Fire1 = new KeyCode[] { (KeyCode)br.ReadUInt16(), (KeyCode)br.ReadUInt16() };
                Crouch = new KeyCode[] { (KeyCode)br.ReadUInt16(), (KeyCode)br.ReadUInt16() };
                Jump = new KeyCode[] { (KeyCode)br.ReadUInt16(), (KeyCode)br.ReadUInt16() };
                Cancel = new KeyCode[] { (KeyCode)br.ReadUInt16(), (KeyCode)br.ReadUInt16() };
                Pickup = new KeyCode[] { (KeyCode)br.ReadUInt16(), (KeyCode)br.ReadUInt16() };
                Drop = new KeyCode[] { (KeyCode)br.ReadUInt16(), (KeyCode)br.ReadUInt16() };
            }
        }

        public static void Save()
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write((ushort)Horizontal_Left[0]); bw.Write((ushort)Horizontal_Left[1]);
                bw.Write((ushort)Horizontal_Right[0]); bw.Write((ushort)Horizontal_Right[1]);
                bw.Write((ushort)Vertical_Forward[0]); bw.Write((ushort)Vertical_Forward[1]);
                bw.Write((ushort)Vertical_Back[0]); bw.Write((ushort)Vertical_Back[1]);
                bw.Write((ushort)Fire1[0]); bw.Write((ushort)Fire1[1]);
                bw.Write((ushort)Crouch[0]); bw.Write((ushort)Crouch[1]);
                bw.Write((ushort)Jump[0]); bw.Write((ushort)Jump[1]);
                bw.Write((ushort)Cancel[0]); bw.Write((ushort)Cancel[1]);
                bw.Write((ushort)Pickup[0]); bw.Write((ushort)Pickup[1]);
                bw.Write((ushort)Drop[0]); bw.Write((ushort)Drop[1]);

                bw.Flush();
                PlayerPrefs.SetString("LoadsonInputManager", Convert.ToBase64String(ms.ToArray()));
            }
        }

        static void LoadDefaults()
        {
            // ripped straight from globalgamemanagers InputManager
            Horizontal_Left = new KeyCode[] { KeyCode.LeftArrow, KeyCode.A };
            Horizontal_Right = new KeyCode[] { KeyCode.RightArrow, KeyCode.D };
            Vertical_Forward = new KeyCode[] { KeyCode.UpArrow, KeyCode.W };
            Vertical_Back = new KeyCode[] { KeyCode.DownArrow, KeyCode.S };
            Fire1 = new KeyCode[] { KeyCode.Mouse0, KeyCode.None };
            Crouch = new KeyCode[] { KeyCode.LeftControl, KeyCode.None };
            Jump = new KeyCode[] { KeyCode.Space, KeyCode.None };
            Cancel = new KeyCode[] { KeyCode.Escape, KeyCode.None };
            Pickup = new KeyCode[] { KeyCode.E, KeyCode.None };
            Drop = new KeyCode[] { KeyCode.Q, KeyCode.None };
        }

        public static KeyCode[] Horizontal_Left, Horizontal_Right, Vertical_Forward, Vertical_Back, Fire1, Crouch, Jump, Cancel, Pickup, Drop;
    }
}
