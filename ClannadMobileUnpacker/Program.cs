using ClannadMobileUnpacker.Formats.PAK;
using ClannadMobileUnpacker.Formats.PSB;
using ClannadMobileUnpacker.Formats.PT2;
using System.Text;

namespace PSBParser
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;

            if (args.Length == 0)
            {
                PrintHelp();
                return;
            }

            string command = args[0].ToLower();

            switch (command)
            {
                case "export":
                    // Usage: export <path_to_psb_or_dir>
                    if (args.Length < 2)
                    {
                        Console.WriteLine("Error: Please provide a path to a PSB file or a directory.");
                        return;
                    }
                    HandleExport(args[1]);
                    break;

                case "import":
                    // Usage: import <psb_path> <csv_path> <output_path>
                    if (args.Length < 3)
                    {
                        Console.WriteLine("Error: Missing arguments for import.");
                        Console.WriteLine("Usage: import <psb_file_or_dir> <csv_file_or_dir>");
                        return;
                    }
                    HandleImport(args[1], args[2]);
                    break;

                case "unpack":
                    // Usage: unpack <tbl_file> <list_txt>
                    if (args.Length < 2)
                    {
                        Console.WriteLine("Error: Provide .tbl file.");
                        return;
                    }
                    ExtractByList(args[1], "files_list.txt");
                    break;

                case "pt2png":
                    // Usage: pt2png <file_or_dir> [output_dir]
                    if (args.Length < 2)
                    {
                        Console.WriteLine("Error: Provide a .pt2 file or a directory containing .pt2 files.");
                        return;
                    }
                    HandlePt2Batch(args[1], args.Length >= 3 ? args[2] : null);
                    break;

                /*case "scrape":
                    if (args.Length < 3)
                    {
                        Console.WriteLine("Error: Provide script directory and output .txt path.");
                        return;
                    }
                    ScrapeAll(args[1], args[2]);
                    break;
                */
                case "disasm":
                    if (args.Length < 2)
                    {
                        Console.WriteLine("Error: Provide a PSB file path.");
                        return;
                    }
                    DisassemblerPSB(args[1]);
                    break;

                default:
                    Console.WriteLine($"Unknown command: {command}");
                    PrintHelp();
                    break;
            }

            Console.WriteLine("\nTask finished.");
        }

        private static void PrintHelp()
        {
            Console.WriteLine("\n=== Clannad Tool Help ===");
            Console.WriteLine("TEXT COMMANDS:");
            Console.WriteLine("  export <path>                - Export text from PSB file or directory to CSV");
            Console.WriteLine("  import <psb> <csv>           - Build PSB from CSV (supports files or directories)");
            Console.WriteLine("  disasm <file.psb>            - Show PSB bytecode structure");
            Console.WriteLine("\nARCHIVE & GRAPHICS:");
            Console.WriteLine("  unpack <tbl>                 - Extract *.pak archive using *.tbl file");
            Console.WriteLine("  pt2png <file.pt2> [out.png]  - Convert texture to PNG");
           // Console.WriteLine("\nRESEARCH:");
           // Console.WriteLine("  scrape <dir> <out.txt>       - Search for all internal file paths in scripts");
            Console.WriteLine("==============================");
        }

        #region Logic Handlers

        private static void HandleExport(string path)
        {
            if (File.Exists(path))
            {
                // Single file: save CSV in the same folder
                string dir = Path.GetDirectoryName(path) ?? "";
                Console.WriteLine($"Exporting file: {Path.GetFileName(path)}");
                TraslatorExport(path, dir);
            }
            else if (Directory.Exists(path))
            {
                // Directory: create "Text" subfolder
                string saveDir = Path.Combine(path, "Text");
                if (!Directory.Exists(saveDir))
                {
                    Directory.CreateDirectory(saveDir);
                }

                string[] files = Directory.GetFiles(path, "*.psb");
                Console.WriteLine($"Found {files.Length} files in directory.");
                foreach (string file in files)
                {
                    Console.WriteLine($"Exporting: {Path.GetFileName(file)}");
                    TraslatorExport(file, saveDir);
                }
            }
            else
            {
                Console.WriteLine("Error: Path does not exist.");
            }
        }

        private static void HandleImport(string psbPath, string csvPath)
        {
            string outPath = string.Empty;
            // Case 1: Single file import
            if (File.Exists(psbPath) && File.Exists(csvPath))
            {
                string root = Path.GetDirectoryName(psbPath);
                outPath = Path.Combine(root, "Export");
                if (!Directory.Exists(outPath))
                {
                    Directory.CreateDirectory(outPath);
                }
                outPath = Path.Combine(outPath, Path.GetFileName(psbPath));

                Console.WriteLine($"Importing single file: {Path.GetFileName(psbPath)}");
                TransalatorImport(psbPath, csvPath, outPath);
            }
            // Case 2: Directory import
            else if (Directory.Exists(psbPath) && Directory.Exists(csvPath))
            {
                string root = Path.GetDirectoryName(psbPath);
                outPath = Path.Combine(root, "Export");
                if (!Directory.Exists(outPath))
                {
                    Directory.CreateDirectory(outPath);
                }

                string[] psbFiles = Directory.GetFiles(psbPath, "*.psb");
                foreach (var file in psbFiles)
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    string csvFile = Path.Combine(csvPath, name + ".csv");

                    if (File.Exists(csvFile))
                    {
                        string saveFile = Path.Combine(outPath, name + ".psb");
                        Console.WriteLine($"Rebuilding: {name}");
                        TransalatorImport(file, csvFile, saveFile);
                    }
                }
            }
            else
            {
                Console.WriteLine("Error: Check if your input PSB and CSV paths match (both must be files or both directories).");
            }
        }

        private static void HandlePt2Batch(string path, string? outPath)
        {
            if (File.Exists(path))
            {
                ConvertPt2(path, outPath);
            }
            else if (Directory.Exists(path))
            {
                string[] files = Directory.GetFiles(path, "*.pt2", SearchOption.AllDirectories);
                if (files.Length == 0)
                {
                    Console.WriteLine("No .pt2 files found in directory.");
                    return;
                }

                Console.WriteLine($"Found {files.Length} files. Starting batch conversion...");
                string targetDir = outPath ?? Path.Combine(path, "Converted_PNG");
                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }

                int count = 0;
                var unpacker = new Pt2Unpacker();

                foreach (string file in files)
                {
                    try
                    {
                        // Maintain subfolder structure relative to input path
                        string relativePath = Path.GetRelativePath(path, file);
                        string finalPngPath = Path.Combine(targetDir, Path.ChangeExtension(relativePath, ".png"));

                        string? subDir = Path.GetDirectoryName(finalPngPath);
                        if (subDir != null && !Directory.Exists(subDir))
                        {
                            Directory.CreateDirectory(subDir);
                        }

                        unpacker.Convert2Png(file, finalPngPath);
                        count++;

                        if (count % 10 == 0 || count == files.Length)
                        {
                            Console.WriteLine($"Progress: {count}/{files.Length}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error converting {Path.GetFileName(file)}: {ex.Message}");
                    }
                }
                Console.WriteLine($"Batch conversion finished. {count} files converted.");
            }
            else 
            {
                Console.WriteLine("Error: Path does not exist.");
            }
        }

        private static void ConvertPt2(string input, string? output)
        {
            string finalOut = output ?? Path.ChangeExtension(input, ".png");
            var unpacker = new Pt2Unpacker();
            unpacker.Convert2Png(input, finalOut);
            Console.WriteLine($"Converted: {Path.GetFileName(input)} -> {Path.GetFileName(finalOut)}");
        }


        #endregion

        #region Existing Methods (Wrappers)

        private static void TraslatorExport(string path, string saveDir)
        {
            var editor = new PsbEditor(path);
            editor.DisassembleForEditing();
            string fileName = Path.GetFileNameWithoutExtension(path);
            editor.ExportToCsv(Path.Combine(saveDir, fileName + ".csv"));
        }

        private static void TransalatorImport(string path, string csv, string savePath)
        {
            var editor = new PsbEditor(path);
            editor.DisassembleForEditing();
            editor.BuildFromCsv(csv, savePath);
        }

        private static void DisassemblerPSB(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }
            new Disassembler(path).Run();
        }

        public static void ExtractByList(string tblPath, string listTxtPath)
        {
            if (!File.Exists(tblPath))
            {
                return;
            }
            string outputDir = Path.Combine(Path.GetDirectoryName(tblPath) ?? "", Path.GetFileNameWithoutExtension(tblPath));
            if (!Directory.Exists(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            var pakManager = new PakManager(tblPath);
            var hashToName = new Dictionary<uint, string>();

            if (File.Exists(listTxtPath))
            {
                foreach (string line in File.ReadAllLines(listTxtPath))
                {
                    string p = line.Trim().Replace("\\", "/");
                    if (string.IsNullOrEmpty(p))
                    {
                        continue;
                    }
                    uint h = pakManager.CalculateScrambledHash(p);
                    if (!hashToName.ContainsKey(h))
                    {
                        hashToName.Add(h, p);
                    }
                }
            }

            foreach (var entry in pakManager.Entries)
            {
                byte[] data = pakManager.ExtractEntry(entry);
                if (data == null)
                    continue;

                string subPath = hashToName.TryGetValue(entry.Hash, out string? name)
                    ? name
                    : $"_unknown/0x{entry.Hash:X8}{GetExtensionByHeader(data)}";

                string full = Path.Combine(outputDir, subPath);
                string? dirName = Path.GetDirectoryName(full);
                if (dirName != null && !Directory.Exists(dirName))
                {
                    Directory.CreateDirectory(dirName);
                }
                File.WriteAllBytes(full, data);
            }
            Console.WriteLine("Extraction complete.");
        }

        private static string GetExtensionByHeader(byte[] data)
        {
            if (data.Length < 4)
                return ".bin";
            if (data[0] == 0x4F && data[1] == 0x67 && data[2] == 0x67 && data[3] == 0x53) // ogg header
                return ".ogg";
            if (data[0] == 0x00 && data[1] == 0x01 && data[2] == 0x10 && data[3] == 0x00) // pt2 header
                return ".pt2";
            return ".bin";
        }

        public static void ScrapeAll(string psbFolder, string outputTxt)
        {
            HashSet<string> paths = new HashSet<string>();
            string[] files = Directory.GetFiles(psbFolder, "*.psb", SearchOption.AllDirectories);
            foreach (var file in files)
            {
                var editor = new PsbEditor(file);
                editor.DisassembleForEditing();
                foreach (var instr in editor.Instructions)
                {
                    if (instr.IsString && instr.StringValue.Contains("/"))
                    {
                        paths.Add(instr.StringValue.ToLower());
                    }
                }
            }
            File.WriteAllLines(outputTxt, paths.OrderBy(x => x));
            Console.WriteLine($"Found {paths.Count} paths. Saved to {outputTxt}");
        }

        #endregion
    }
}