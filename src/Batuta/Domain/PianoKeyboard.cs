namespace Batuta.Domain
{
    // The 61-key Virtual Piano layout, C2 to C7: one character per key, in pitch order.
    public static class PianoKeyboard
    {
        public const string Layout = "1!2@34$5%6^78*9(0qQwWeErtTyYuiIoOpPasSdDfgGhHjJklLzZxcCvVbBnm";
        public const int KeyCount = 61;

        private static readonly int[] Lookup = BuildLookup();

        private static int[] BuildLookup()
        {
            var table = new int[128];
            for (int i = 0; i < table.Length; i++) table[i] = -1;
            for (int i = 0; i < Layout.Length; i++) table[Layout[i]] = i;

            // Shift on a key that has no black key to its right (E, B) sounds the next white key.
            const string whites = "370ruafkxn";
            const string shifted = "#&)RUAFKXN";
            for (int i = 0; i < whites.Length; i++) table[shifted[i]] = table[whites[i]] + 1;
            return table;
        }

        // The key a sheet character plays, or -1 when the character is not a key.
        public static int IndexOf(char c)
        {
            return c < 128 ? Lookup[c] : -1;
        }

        public static char CharAt(int key)
        {
            return Layout[key];
        }

        public static bool IsBlack(int key)
        {
            int pitch = key % 12;
            return pitch == 1 || pitch == 3 || pitch == 6 || pitch == 8 || pitch == 10;
        }

        // The physical key to press: a black key is Shift plus the white key to its left.
        public static char PhysicalKey(int key)
        {
            return IsBlack(key) ? Layout[key - 1] : Layout[key];
        }

        // How many white keys sit to the left of `key`.
        public static int WhiteKeysBefore(int key)
        {
            int count = 0;
            for (int i = 0; i < key; i++)
            {
                if (!IsBlack(i)) count++;
            }
            return count;
        }

        // Moves a key by `semitones`. A note that would leave the keyboard is folded back by
        // whole octaves, which keeps its name; `folded` tells whether that happened.
        public static int Transpose(int key, int semitones, out bool folded)
        {
            int moved = key + semitones;
            folded = false;
            while (moved < 0)
            {
                moved += 12;
                folded = true;
            }
            while (moved >= KeyCount)
            {
                moved -= 12;
                folded = true;
            }
            return moved;
        }
    }
}
