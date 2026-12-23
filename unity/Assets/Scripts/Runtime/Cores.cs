// The person finder works in short bursts with a rest in between, and Android puts such threads on the phone's slow cores: a test
// report (Dimensity 7300, 0.9.36) showed 126 ms for a look that the fast cores do in about 30. Here the finder's thread asks for
// the fast cores, and the threads the AI library starts from it inherit that (measured on ARM: tools/eyes). It also gives way to
// the game a little. Only if the phone has at least four fast cores: with two, the game itself and ARCore need them, and the finder
// has to stay on the slow ones (0.9.39), where it looks less often. It is hit rate against smoothness, and there smoothness wins.
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace TorchTag
{
    public static class Cores
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("c")] static extern int sched_setaffinity(int thread, UIntPtr size, ref ulong mask);
        [DllImport("c")] static extern int setpriority(int which, int who, int nice);
#else
        static int sched_setaffinity(int thread, UIntPtr size, ref ulong mask) => -1; static int setpriority(int which, int who, int nice) => -1;
#endif
        static bool read, half; static ulong fast, slow; static int count; static string kept = "all cores";
        public static string Info => kept;
        // the chip can count in half precision (ARM chips since about 2018)
        public static bool Half { get { Read(); return half; } }

        static long Number(string file) { try { return File.Exists(file) ? long.Parse(File.ReadAllText(file).Trim()) : -1; } catch { return -1; } }
        // which cores are not the slowest kind. strength: one number per core, 0 or less = not known
        public static ulong Faster(long[] strength, out int n)
        {
            long low = long.MaxValue, high = 0; foreach (long s in strength) if (s > 0) { low = Math.Min(low, s); high = Math.Max(high, s); }
            ulong m = 0; n = 0; if (high <= low) return 0; for (int i = 0; i < strength.Length && i < 64; i++) if (strength[i] > low) { m |= 1UL << i; n++; }
            return m;
        }
        static void Read()
        {
            if (read) return; read = true;
            try { half = File.ReadAllText("/proc/cpuinfo").Contains("asimdhp"); } catch { }
            var s = new long[16]; int known = 0; for (int i = 0; i < 16; i++) if ((s[i] = Number("/sys/devices/system/cpu/cpu" + i + "/cpu_capacity")) > 0) known++;
            if (known < 4) for (int i = 0; i < 16; i++) s[i] = Number("/sys/devices/system/cpu/cpu" + i + "/cpufreq/cpuinfo_max_freq");
            fast = Faster(s, out count); for (int i = 0; i < 16; i++) if (s[i] > 0 && (fast & 1UL << i) == 0) slow |= 1UL << i;
        }
        // called by a thread for itself, before it starts any helpers
        public static void Mine()
        {
            Read(); try { setpriority(0, 0, 2); } catch { }
            if (count < 1) return; ulong m = count < 4 ? slow : fast; if (m == 0) return; try { if (sched_setaffinity(0, (UIntPtr)8, ref m) == 0) kept = count < 4 ? "slow cores (only " + count + " fast)" : count + " fast cores"; } catch { }
        }
    }
}
