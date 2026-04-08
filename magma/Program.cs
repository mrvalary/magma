using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
namespace magma
{
    internal static class Program
    {
        private static readonly int[,] SBoxes =
        {
            { 12, 4, 6, 2, 10, 5, 11, 9, 14, 8, 13, 7, 0, 3, 15, 1 },
            { 6, 8, 2, 3, 9, 10, 5, 12, 1, 14, 4, 7, 11, 13, 0, 15 },
            { 11, 3, 5, 8, 2, 15, 10, 13, 14, 1, 7, 4, 12, 9, 6, 0 },
            { 12, 8, 2, 1, 13, 4, 15, 6, 7, 0, 10, 5, 3, 14, 9, 11 },
            { 7, 15, 5, 10, 8, 1, 6, 13, 0, 9, 3, 14, 11, 4, 2, 12 },
            { 5, 13, 15, 6, 9, 2, 12, 10, 11, 7, 8, 1, 4, 3, 14, 0 },
            { 8, 14, 2, 5, 6, 9, 1, 12, 15, 4, 11, 0, 13, 10, 3, 7 },
            { 1, 7, 14, 13, 0, 5, 8, 3, 4, 15, 10, 6, 9, 12, 11, 2 }
        };

        private static StreamWriter _writer = null;

        private static void Main()
        {
            Encoding win1251 = Encoding.GetEncoding(1251);

            string plainText = "ПОПОВИЧВ";

            string[] keyParts =
            {
                "ВЕЛИ",
                "КИЙШ",
                "ИФРР",
                "АЗГО",
                "ДАТЬ",
                "НЕПР",
                "ОСТО",
                "ЗНАЮ"
            };

            string outputPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "result.txt");

            using (_writer = new StreamWriter(outputPath, false, Encoding.UTF8))
            {
                PrintHeader(plainText, keyParts, win1251);

                byte[] textBytes = win1251.GetBytes(plainText);
                ValidateText(textBytes, plainText);

                uint h = ToUInt32BigEndian(textBytes, 0);
                uint l = ToUInt32BigEndian(textBytes, 4);

                uint[] keys = keyParts.Select(k => KeyPartToUInt32(k, win1251)).ToArray();
                int[] keyOrder = BuildKeyOrder();

                PrintInitialBlock(h, l);

                for (int round = 0; round < 32; round++)
                {
                    int roundNumber = round + 1;
                    int keyIndex = keyOrder[round];
                    uint ki = keys[keyIndex];

                    WriteLine();
                    WriteLine(new string('=', 90));
                    WriteLine($"Раунд {roundNumber}:");
                    WriteLine(new string('=', 90));

                    WriteLine("Таблица 5 - Половины блока");
                    WriteLine($"H{round} = {FormatBinary32(h)}");
                    WriteLine($"L{round} = {FormatBinary32(l)}");
                    WriteLine();

                    uint x = unchecked(l + ki);

                    WriteLine("Таблица 6 - Сложение по модулю 2^32");
                    WriteLine($"L{round} = {l} = {FormatBinary32(l)}");
                    WriteLine($"k{keyIndex + 1} = {ki} = {FormatBinary32(ki)}   ({keyParts[keyIndex]})");
                    WriteLine($"X{roundNumber} = (L{round} + k{keyIndex + 1}) mod 2^32 = {x} = {FormatBinary32(x)}");
                    WriteLine();

                    int[] xij = SplitToNibbles(x);
                    int[] yij = Substitute(xij);

                    WriteLine("Таблица 7 - Замена фрагментов");
                    WriteLine($"x{roundNumber}j: {string.Join(" ", xij)}");
                    WriteLine($"y{roundNumber}j: {string.Join(" ", yij)}");
                    WriteLine();

                    uint y = JoinNibbles(yij);
                    uint z = RotateLeft11(y);
                    uint xor = h ^ z;

                    WriteLine("Таблица 8 - Циклический сдвиг");
                    WriteLine($"Y{roundNumber} = Σ y{roundNumber}j = {FormatBinary32(y)}");
                    WriteLine($"Z{roundNumber} = Y{roundNumber} <<< 11 = {FormatBinary32(z)}");
                    WriteLine();

                    WriteLine("Таблица 9 - Сложение по модулю 2");
                    WriteLine($"H{round} = {FormatBinary32(h)}");
                    WriteLine($"Z{roundNumber} = {FormatBinary32(z)}");
                    WriteLine($"H{round} ⊕ Z{roundNumber} = {FormatBinary32(xor)}");
                    WriteLine();

                    uint nextH = l;
                    uint nextL = xor;

                    WriteLine("Итог раунда");
                    WriteLine($"H{roundNumber} = L{round} = {FormatBinary32(nextH)} ({nextH})");
                    WriteLine($"L{roundNumber} = H{round} ⊕ Z{roundNumber} = {FormatBinary32(nextL)} ({nextL})");

                    h = nextH;
                    l = nextL;
                }

                WriteLine();
                WriteLine(new string('=', 90));
                WriteLine("Раунд 33:");
                WriteLine(new string('=', 90));
                WriteLine($"H33 = {FormatBinary32(l)}");
                WriteLine($"L33 = {FormatBinary32(h)}");
                WriteLine();

                string finalCipher = $"{FormatBinary32(l)} {FormatBinary32(h)}";
                WriteLine($"Шифрограмма: {finalCipher}");
            }

            Console.WriteLine("Готово. Результат записан в файл:");
            Console.WriteLine(outputPath);
        }

        private static void PrintHeader(string plainText, string[] keyParts, Encoding encoding)
        {
            WriteLine("КОМБИНИРОВАННЫЕ ШИФРЫ");
            WriteLine();

            WriteLine($"Открытый текст: {plainText}");
            WriteLine("Коды символов Windows-1251:");
            foreach (char ch in plainText)
            {
                byte b = encoding.GetBytes(new[] { ch })[0];
                WriteLine($"{ch} = {b} = {FormatBinary8(b)}");
            }

            WriteLine();
            WriteLine("Ключевые элементы:");
            for (int i = 0; i < keyParts.Length; i++)
            {
                uint value = KeyPartToUInt32(keyParts[i], encoding);
                WriteLine($"{i + 1}) {keyParts[i]} = {FormatBinary32(value)} = {value}");
            }
        }

        private static void PrintInitialBlock(uint h, uint l)
        {
            WriteLine();
            WriteLine("Начальный блок:");
            WriteLine($"H0 = {FormatBinary32(h)} = {h}");
            WriteLine($"L0 = {FormatBinary32(l)} = {l}");
        }

        private static void ValidateText(byte[] textBytes, string plainText)
        {
            if (plainText.Length != 8)
            {
                throw new ArgumentException("Открытый текст должен содержать ровно 8 символов.");
            }

            if (textBytes.Length != 8)
            {
                throw new ArgumentException("После кодировки Windows-1251 текст должен занимать ровно 8 байт.");
            }
        }

        private static int[] BuildKeyOrder()
        {
            var order = new List<int>(32);

            for (int i = 0; i < 3; i++)
            {
                for (int k = 0; k < 8; k++)
                {
                    order.Add(k);
                }
            }

            for (int k = 7; k >= 0; k--)
            {
                order.Add(k);
            }

            return order.ToArray();
        }

        private static uint KeyPartToUInt32(string keyPart, Encoding encoding)
        {
            if (keyPart.Length != 4)
            {
                throw new ArgumentException($"Ключевой элемент \"{keyPart}\" должен содержать ровно 4 символа.");
            }

            byte[] bytes = encoding.GetBytes(keyPart);
            if (bytes.Length != 4)
            {
                throw new ArgumentException($"Ключевой элемент \"{keyPart}\" должен занимать ровно 4 байта в Windows-1251.");
            }

            return ToUInt32BigEndian(bytes, 0);
        }

        private static uint ToUInt32BigEndian(byte[] bytes, int offset)
        {
            return ((uint)bytes[offset] << 24)
                 | ((uint)bytes[offset + 1] << 16)
                 | ((uint)bytes[offset + 2] << 8)
                 | bytes[offset + 3];
        }

        private static int[] SplitToNibbles(uint value)
        {
            int[] result = new int[8];

            for (int i = 0; i < 8; i++)
            {
                int shift = (7 - i) * 4;
                result[i] = (int)((value >> shift) & 0xF);
            }

            return result;
        }

        private static int[] Substitute(int[] xij)
        {
            int[] yij = new int[8];

            for (int i = 0; i < 8; i++)
            {
                yij[i] = SBoxes[i, xij[i]];
            }

            return yij;
        }

        private static uint JoinNibbles(int[] nibbles)
        {
            uint result = 0;

            for (int i = 0; i < nibbles.Length; i++)
            {
                result = (result << 4) | (uint)(nibbles[i] & 0xF);
            }

            return result;
        }

        private static uint RotateLeft11(uint value)
        {
            return (value << 11) | (value >> 21);
        }

        private static string FormatBinary8(byte value)
        {
            string bits = Convert.ToString(value, 2).PadLeft(8, '0');
            return bits.Insert(4, " ");
        }

        private static string FormatBinary32(uint value)
        {
            string bits = Convert.ToString(value, 2).PadLeft(32, '0');

            return string.Join(" ",
                Enumerable.Range(0, 8)
                    .Select(i => bits.Substring(i * 4, 4)));
        }

        private static void WriteLine()
        {
            _writer.WriteLine();
        }

        private static void WriteLine(string text)
        {
            _writer.WriteLine(text);
        }
    }
}