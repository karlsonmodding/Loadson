#if !LoadsonAPI
using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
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
            for (int i = 0; i < code.Count; i++)
            {
                var instr = code[i];
                if (instr.opcode != OpCodes.Call || !(instr.operand is MethodInfo mi) || mi.DeclaringType != typeof(Input))
                    continue;

                var parameters = mi.GetParameters();
                if (!mi.IsStatic || parameters.Length != 1 || parameters[0].ParameterType != typeof(string))
                {
                    LogInputError(mi.ToString(), "unsupported input signature");
                    continue;
                }

                var prev = i > 0 ? code[i - 1] : null;
                if (prev?.opcode != OpCodes.Ldstr || !(prev.operand is string name))
                {
                    LogInputError(mi.Name, "expected a literal input name");
                    continue;
                }

                string call = $"{mi.Name}(\"{name}\")";
                if (instr.labels.Count != 0 || instr.blocks.Count != 0 || prev.blocks.Count != 0)
                {
                    LogInputError(call, "cannot safely rewrite a branch target or exception boundary");
                    continue;
                }

                var proxy = typeof(Proxy).GetNestedType(mi.Name)?.GetMethod(name,
                    BindingFlags.Public | BindingFlags.Static, null, System.Type.EmptyTypes, null);
                if (proxy == null || proxy.ReturnType != mi.ReturnType)
                {
                    LogInputError(call, $"missing or incompatible Proxy.{mi.Name}.{name}()");
                    continue;
                }

                instr.labels.AddRange(prev.labels);
                instr.operand = proxy;
                code.RemoveAt(--i);
            }
            return code;
        }

        private static void LogInputError(string call, string reason)
        {
            Console.Log($"[ERROR] PlayerMovement.MyInput could not redirect UnityEngine.Input call {call}: {reason}. Using Unity input for this call.");
        }
    }
}
#endif
