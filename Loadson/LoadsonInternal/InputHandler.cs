using HarmonyLib;
using Mono.Cecil.Cil;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Security.Policy;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace LoadsonInternal
{
    public static class InputHandler
    {
        // Unity proxy functions (replaces original <method>("<string>") with <method>.<string> to try to optimise string comparison away.
        // regardless i still have to lookup the assigned keys so we kinda trade that speed.
        public static class Proxy
        {
            public static class GetAxisRaw
            {
                public static float Horizontal()
                {
                    int positive = (Input.GetKey(Launcher.KeyBinds.Horizontal_Right[0]) || Input.GetKey(Launcher.KeyBinds.Horizontal_Right[1])) ? 1 : 0;
                    int negative = (Input.GetKey(Launcher.KeyBinds.Horizontal_Left[0]) || Input.GetKey(Launcher.KeyBinds.Horizontal_Left[1])) ? 1 : 0;
                    return positive - negative;
                }

                public static float Vertical()
                {
                    int positive = (Input.GetKey(Launcher.KeyBinds.Vertical_Forward[0]) || Input.GetKey(Launcher.KeyBinds.Vertical_Forward[1])) ? 1 : 0;
                    int negative = (Input.GetKey(Launcher.KeyBinds.Vertical_Back[0]) || Input.GetKey(Launcher.KeyBinds.Vertical_Back[1])) ? 1 : 0;
                    return positive - negative;
                }
            }

            public static class GetButtonDown
            {
                public static bool Cancel()
                {
                    return Input.GetKeyDown(Launcher.KeyBinds.Cancel[0]) || Input.GetKeyDown(Launcher.KeyBinds.Cancel[1]);
                }

                public static bool Crouch()
                {
                    return Input.GetKeyDown(Launcher.KeyBinds.Crouch[0]) || Input.GetKeyDown(Launcher.KeyBinds.Crouch[1]);
                }

                public static bool Pickup()
                {
                    return Input.GetKeyDown(Launcher.KeyBinds.Pickup[0]) || Input.GetKeyDown(Launcher.KeyBinds.Pickup[1]);
                }

                public static bool Drop()
                {
                    return Input.GetKeyDown(Launcher.KeyBinds.Drop[0]) || Input.GetKeyDown(Launcher.KeyBinds.Drop[1]);
                }
            }

            public static class GetButtonUp
            {
                public static bool Crouch()
                {
                    return Input.GetKeyUp(Launcher.KeyBinds.Crouch[0]) || Input.GetKeyUp(Launcher.KeyBinds.Crouch[1]);
                }

                public static bool Fire1()
                {
                    return Input.GetKeyUp(Launcher.KeyBinds.Fire1[0]) || Input.GetKeyUp(Launcher.KeyBinds.Fire1[1]);
                }
            }

            public static class GetButton
            {
                public static bool Jump()
                {
                    return Input.GetKey(Launcher.KeyBinds.Jump[0]) || Input.GetKey(Launcher.KeyBinds.Jump[1]);
                }
                
                public static bool Crouch()
                {
                    return Input.GetKey(Launcher.KeyBinds.Crouch[0]) || Input.GetKey(Launcher.KeyBinds.Crouch[1]);
                }

                public static bool Fire1()
                {
                    return Input.GetKey(Launcher.KeyBinds.Fire1[0]) || Input.GetKey(Launcher.KeyBinds.Fire1[1]);
                }
            }
        }

        public static IEnumerable<CodeInstruction> MyInputTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            // this essentially converts the game's IL:
            // ldstr   "Horizontal"
            // call    float32 UnityEngine.Input::GetAxisRaw(string)
            // to something like:
            // call    float32 LoadsonInternal.InputHandler.Proxy.GetAxisRaw::Horizontal()
            var code = new List<CodeInstruction>(instructions);
            for (int i = 1; i < code.Count; i++)
            {
                var instr = code[i];
                var prev = code[i - 1];
                if (instr.opcode != OpCodes.Call || !(instr.operand is MethodInfo mi) ||
                    prev.opcode != OpCodes.Ldstr || !(prev.operand is string name))
                    continue;
                // remove ldstr and carry over labels
                instr.labels.AddRange(prev.labels);
                code.RemoveAt(i - 1);
                var search = typeof(Proxy).FullName + "+" + mi.Name + ":" + name;
                code[--i].operand = AccessTools.Method(search);
                if (code[i].operand == null)
                    Console.Log($"[ERROR] Couldn't find proxy function for {mi.Name}(\"{name}\"). Searched for {search}");
            }
            return code;
        }

        public static IEnumerable<CodeInstruction> DebugUpdateTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            for (int i = 1; i < code.Count; i++)
            {
                var instr = code[i];
                var prev = code[i - 1];
                if (instr.opcode != OpCodes.Call || !(instr.operand is MethodInfo mi) ||
                    prev.opcode != OpCodes.Ldc_I4_S || !(prev.operand is sbyte value))
                    continue;
                // remove ldc.i4.s and carry over labels
                instr.labels.AddRange(prev.labels);
                code.RemoveAt(i - 1);
                if (value == 9 && mi.Name == "GetKeyDown")
                    code[--i].operand = AccessTools.Method(typeof(Proxy), "GetKeyDown");
                else
                    Console.Log($"[ERROR] Don't know how to patch Debug::Update call of GetKeyDown({value})");
            }
            return code;
        }
    }
}
