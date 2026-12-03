using System.Numerics;

namespace Boom.Remake.IO;

public static class BitHelper
{
    public static T And<T>(T value, T mask) where T : IBinaryInteger<T> => value & mask;
    public static T Or<T>(T value, T mask) where T : IBinaryInteger<T> => value | mask;
    public static T Xor<T>(T value, T mask) where T : IBinaryInteger<T> => value ^ mask;
    public static T Not<T>(T value) where T : IBinaryInteger<T> => ~value;
    public static T ShiftLeft<T>(T value, int count) where T : IBinaryInteger<T> => value << count;
    public static T ShiftRight<T>(T value, int count) where T : IBinaryInteger<T> => value >> count;
    public static T ShiftRightUnsigned<T>(T value, int count) where T : IBinaryInteger<T> => value >>> count;
}
