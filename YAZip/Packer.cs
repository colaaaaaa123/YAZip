using SoulsFormats;
using SoulsFormats.Cryptography;

namespace YAZip
{
    internal class Packer
    {
        /// <summary>
        /// Packs files to BHD/BDT pair.
        /// </summary>
        public static string Pack(string filePath, string writePath, string password, IProgress<(double value, string status)> progress)
        {
            var bhdWriter = new BHD5(BHD5.Game.DarkSouls3)
            {
                Unk05 = true,
                Salt = "NTC_YAZip",
            };

            var fileDir = Directory.GetParent(filePath);
            var fileName = filePath.Replace($"{fileDir}\\", "");
            var pairName = fileName;
            string pathBDT = Path.Combine(writePath, $"{pairName}.bdt");
            string pathBHD = Path.Combine(writePath, $"{pairName}.bhd");

            if (File.Exists(pathBDT)) File.Delete(pathBDT);
            if (File.Exists(pathBHD)) File.Delete(pathBHD);

            var allFullPaths = Directory.GetFiles(filePath, "*", SearchOption.AllDirectories);

            var relPaths = allFullPaths
                .Select(p => Path.GetRelativePath(filePath, p).Replace('\\', '/'))
                .ToArray();

            int fileCount = relPaths.Length;

            int bucketCount = PickBucketCount(relPaths, 2.0, 2.5, 3.0);
            Console.WriteLine($"Buckets: {bucketCount}");

            var preCounts = new int[bucketCount];
            foreach (var rel in relPaths)
            {
                ulong h = HashHelper.FromPathHash(rel);
                int idx = (int)(h % (ulong)bucketCount);
                preCounts[idx]++;
            }

            var buckets = new BHD5.Bucket[bucketCount];
            for (int i = 0; i < bucketCount; i++)
            {
                var bk = new BHD5.Bucket();
                bk.Capacity = Math.Max(0, preCounts[i]);   // List<T>.Capacity
                buckets[i] = bk;
            }

            using var bhdStream = File.Create(pathBHD);
            using var bdtStream = File.Create(pathBDT);

            long written = 0;
            for (int i = 0; i < fileCount; i++)
            {
                var full = Path.Combine(filePath, relPaths[i].Replace('/', Path.DirectorySeparatorChar));

                byte[] bytes;
                try
                {
                    bytes = File.ReadAllBytes(full);
                }
                catch (IOException e)
                {
                    return $"Cannot {Path.GetFileName(full)} write to bdt. {e.Message}";
                }

                string headerPath = "\\" + relPaths[i]; // 用于 UI 展示
                string hashPath = relPaths[i];          // 用于 FromPathHash

                ulong fnHash = HashHelper.FromPathHash(hashPath);
                int hashIndex = (int)(fnHash % (ulong)bucketCount);

                var header = new BHD5.FileHeader
                {
                    FileNameHash = fnHash,
                    FileOffset = written,
                    PaddedFileSize = bytes.Length,
                    // 不填 UnpaddedFileSize
                };

                buckets[hashIndex].Add(header);

                bdtStream.Write(bytes, 0, bytes.Length);
                written += bytes.Length;

                progress?.Report(((double)(i + 1) / fileCount,
                    $"Packing {headerPath} ({i + 1}/{fileCount}) bucket[{hashIndex}]({hashPath})[{header.FileNameHash}]..."));
            }

            foreach (var bk in buckets)
                bhdWriter.Buckets.Add(bk);

            bhdWriter.Write(bhdStream);

            PrintDistribution(relPaths, bucketCount);
            PrintHashCollisions(relPaths);

            progress?.Report((1, "Packing complete!"));
            return null;
        }

        private static int PickBucketCount(string[] relPaths, params double[] lambdas)
        {
            int n = relPaths.Length;
            int bestM = 0;
            (int empty, int maxB) bestScore = (int.MaxValue, int.MaxValue);

            foreach (double lambda in lambdas)
            {
                int m = NextPrime((int)Math.Ceiling(n / lambda));
                var counts = new int[m];
                foreach (var rel in relPaths)
                {
                    ulong h = HashHelper.FromPathHash(rel);
                    counts[(int)(h % (ulong)m)]++;
                }
                int empty = counts.Count(c => c == 0);
                int maxB = counts.Max();

                var score = (empty, maxB);
                if (score.CompareTo(bestScore) < 0)
                {
                    bestScore = score;
                    bestM = m;
                }
            }
            return bestM;
        }

        private static void PrintDistribution(string[] relPaths, int m)
        {
            var counts = new int[m];
            foreach (var rel in relPaths)
            {
                ulong h = HashHelper.FromPathHash(rel);
                counts[(int)(h % (ulong)m)]++;
            }

            int empty = counts.Count(c => c == 0);
            int maxB = counts.Max();
            double avg = counts.Average();

            Console.WriteLine($"[Buckets] empty={empty}/{m}, max={maxB}, avg={avg:F2}");
        }

        private static void PrintHashCollisions(string[] relPaths)
        {
            var freq = new Dictionary<ulong, int>(relPaths.Length);
            foreach (var rel in relPaths)
            {
                ulong h = HashHelper.FromPathHash(rel);
                if (!freq.TryGetValue(h, out int c)) freq[h] = 1;
                else freq[h] = c + 1;
            }

            foreach (var kv in freq)
            {
                if (kv.Value > 1)
                    Console.WriteLine($"[Collision] hash={kv.Key} count={kv.Value}");
            }
        }

        private static int NextPrime(int n)
        {
            if (n <= 2) return 2;
            if ((n & 1) == 0) n++;
            for (; ; n += 2)
            {
                bool isPrime = true;
                int limit = (int)Math.Sqrt(n);
                for (int d = 3; d <= limit; d += 2)
                {
                    if (n % d == 0) { isPrime = false; break; }
                }
                if (isPrime) return n;
            }
        }
    }
}
