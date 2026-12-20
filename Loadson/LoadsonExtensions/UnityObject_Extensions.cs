namespace LoadsonExtensions
{
    public static class UnityObject_Extensions
    {
        public static void Destroy(this UnityEngine.Object @object)
        {
#if !LoadsonAPI
            UnityEngine.Object.Destroy(@object);
#endif
        }
        public static void DestroyImmediate(this UnityEngine.Object @object)
        {
#if !LoadsonAPI
            UnityEngine.Object.DestroyImmediate(@object);
#endif
        }
    }
}
