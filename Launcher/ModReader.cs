#if !LoadsonAPI
using System.IO;

namespace LoadsonPackages
{
    internal sealed class ModReader : BinaryReader
    {
        internal ModReader(string path) : base(File.OpenRead(path)) { }

        internal void ReadLegacyHeader(int dependencyCount)
        {
            if (dependencyCount != 0)
                throw new InvalidDataException("Legacy mods that require other mods are no longer supported.");
            ReadInt32(); // Unused workshop ID precedes the assembly.
        }

        internal int ReadSize()
        {
            int length = ReadInt32();
            if (length < 0 || length > BaseStream.Length - BaseStream.Position)
                throw new InvalidDataException("Invalid mod section length.");
            return length;
        }

        internal byte[] ReadSection(int limit = int.MaxValue)
        {
            int length = ReadSize();
            if (length > limit) throw new InvalidDataException("Mod section exceeds size limit.");
            byte[] data = ReadBytes(length);
            if (data.Length != length) throw new EndOfStreamException();
            return data;
        }
    }
}
#endif
