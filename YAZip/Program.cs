using System.Reflection;

namespace YAZip
{

    class Program
    {
        // CS8618
        private static IProgress<(double value, string status)>? Progress;

        static void Main(string[] args)
        {
            if (args.Length == 0)
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                Console.WriteLine(
                    $"{assembly.GetName().Name} {assembly.GetName().Version}\n\n" +
                    "Drag and drop a folder onto the exe to bundle it,\n" +
                    "or unbundle a bundled file by drag and drop bhd or bdt packed with YAZip.\n\n" +
                    "FromSoft game files were Nnt packed with this tool and will not be unpackable. \n\n" +
                    "Press any key to exit."
                    );
                Console.ReadKey();
                return;
            }

            var watch = new System.Diagnostics.Stopwatch();
            watch.Start();
            Progress = new Progress<(double value, string status)>(ProgressReport);

            foreach (var arg in args)
            {
                if (arg.StartsWith("-")) { continue; }

                var writePath = Directory.GetParent(arg).ToString();
                string error;
                FileAttributes attr = File.GetAttributes(arg);
                string password = null;

                if ((attr & FileAttributes.Directory) == FileAttributes.Directory)
                {
                    error = Packer.Pack(arg, writePath, password, Progress);
                    if (error != null)
                    {
                        Console.WriteLine(error);
                    }
                }
            }

            watch.Stop();
            Console.WriteLine($"Execution Time: {watch.ElapsedMilliseconds} ms");
            Console.ReadLine();
        }

        private static void ProgressReport((double value, string message) obj)
        {
            var percent = obj.value * 100;
            Console.WriteLine($"{(int)percent} %: {obj.message}");
        }
    }
}
