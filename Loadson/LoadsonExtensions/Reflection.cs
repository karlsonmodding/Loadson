// this file is here for compatibility reasons.
// new mods should use the new LoadsonMDK which uses a Publicizer on Assembly-CSharp
#if !LoadsonAPI
using System;

namespace LoadsonExtensions
{
    public static class Reflection
    {
        public static T ReflectionGet<T>(this object obj, string FieldName)
        {
            return (T)obj.GetType().GetField(FieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(obj);
        }
        public static void ReflectionSet<T>(this object obj, string FieldName, T value)
        {
            obj.GetType().GetField(FieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).SetValue(obj, value);
        }
        public static void ReflectionInvoke(this object obj, string MethodName) => ReflectionInvoke(obj, MethodName, Array.Empty<object>());
        public static void ReflectionInvoke(this object obj, string MethodName, params object[] Args)
        {
            obj.GetType().GetMethod(MethodName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(obj, Args);
        }
        public static T ReflectionInvoke<T>(this object obj, string MethodName) => ReflectionInvoke<T>(obj, MethodName, Array.Empty<object>());
        public static T ReflectionInvoke<T>(this object obj, string MethodName, params object[] Args)
        {
            return (T)obj.GetType().GetMethod(MethodName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(obj, Args);
        }
    }
}
#endif