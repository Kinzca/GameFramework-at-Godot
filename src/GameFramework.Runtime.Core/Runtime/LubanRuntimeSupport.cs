using System.Globalization;
using System.Text;

namespace Luban;

/// <summary>
/// Minimal runtime base class required by Luban-generated config beans.
/// </summary>
public abstract class BeanBase
{
    /// <summary>Gets the generated Luban type id.</summary>
    public abstract int GetTypeId();
}

/// <summary>
/// Exception raised when generated Luban config bytes cannot be deserialized.
/// </summary>
public sealed class SerializationException : Exception
{
    /// <summary>Creates a serialization exception.</summary>
    public SerializationException()
    {
    }

    /// <summary>Creates a serialization exception with a message.</summary>
    public SerializationException(string message)
        : base(message)
    {
    }
}

/// <summary>
/// Small binary reader for the Luban-generated cs-bin tables used by this project.
/// </summary>
public sealed class ByteBuf
{
    private readonly byte[] _data;
    private int _position;

    /// <summary>Creates a reader over generated Luban bytes.</summary>
    public ByteBuf(byte[] data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
    }

    /// <summary>Gets the remaining byte count.</summary>
    public int Size => _data.Length - _position;

    /// <summary>Reads a generated table size or collection length.</summary>
    public int ReadSize()
    {
        return ReadCompactNonNegativeInt32();
    }

    /// <summary>Reads a generated integer value.</summary>
    public int ReadInt()
    {
        return ReadCompactNonNegativeInt32();
    }

    /// <summary>Reads a generated boolean value.</summary>
    public bool ReadBool()
    {
        return ReadByte() != 0;
    }

    /// <summary>Reads a generated single-precision floating-point value.</summary>
    public float ReadFloat()
    {
        EnsureAvailable(sizeof(float));
        var value = BitConverter.ToSingle(_data, _position);
        _position += sizeof(float);
        return value;
    }

    /// <summary>Reads a generated UTF-8 string value.</summary>
    public string ReadString()
    {
        var byteCount = ReadSize();
        if (byteCount == 0)
        {
            return string.Empty;
        }

        EnsureAvailable(byteCount);
        var value = Encoding.UTF8.GetString(_data, _position, byteCount);
        _position += byteCount;
        return value;
    }

    private int ReadCompactNonNegativeInt32()
    {
        var first = ReadByte();
        if (first < 0x80)
        {
            return first;
        }

        if (first < 0xC0)
        {
            return ((first & 0x3F) << 8) | ReadByte();
        }

        if (first < 0xE0)
        {
            return ((first & 0x1F) << 16) | (ReadByte() << 8) | ReadByte();
        }

        if (first < 0xF0)
        {
            return ((first & 0x0F) << 24) | (ReadByte() << 16) | (ReadByte() << 8) | ReadByte();
        }

        throw new SerializationException("Unsupported Luban compact integer encoding.");
    }

    private int ReadByte()
    {
        EnsureAvailable(1);
        return _data[_position++];
    }

    private void EnsureAvailable(int byteCount)
    {
        if (byteCount < 0 || _position + byteCount > _data.Length)
        {
            throw new SerializationException("Generated Luban byte data ended unexpectedly.");
        }
    }
}

/// <summary>
/// String formatting helpers used by Luban-generated ToString implementations.
/// </summary>
public static class StringUtil
{
    /// <summary>Formats a collection for generated diagnostic strings.</summary>
    public static string CollectionToString<T>(IEnumerable<T> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return "[" + string.Join(", ", values.Select(value => Convert.ToString(value, CultureInfo.InvariantCulture))) + "]";
    }
}
