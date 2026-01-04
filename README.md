# Clannad Mobile Tool

A command-line utility for unpacking, translating, and analyzing the mobile version of *Clannad*. This tool handles script files (PSB), archives (PAK/TBL), and textures (PT2).

## Features

- **Text Export/Import**: Convert PSB scripts to CSV for translation and back.
- **Archive Extraction**: Unpack `.pak` archives using `.tbl` tables.
- **Texture Conversion**: Batch convert `.pt2` images to standard `.png`.
- **Disassembly**: Inspect the internal bytecode of PSB files.

---

## Usage

Run the tool from the command line using the following syntax:

### 1. Translation Commands

**Export text to CSV:**
Extracts all text from a single PSB file or an entire directory.
```bash
ClannadMobileUnpacker.exe export <path_to_psb_or_dir>
```
Outputs CSV files to a created "Text" directory.

**Import text from CSV:**
Injects translated text from CSV files back into the PSB format.

```bash
ClannadMobileUnpacker.exe import <psb_path> <csv_path>
```
The rebuilt files will be placed in an "Export" folder.

### 2. Archive & Graphics Commands
**Unpack PAK Archives:**
Extracts files from a .pak archive. You must point to the associated .tbl file.
```bash
ClannadMobileUnpacker.exe unpack <file.tbl>
```

#### Convert PT2 to PNG:
Converts .pt2 graphics to .png. Supports single files or batch conversion for entire folders.
```bash
ClannadMobileUnpacker.exe pt2png <file_or_dir> [output_dir]
```

#### Disassemble PSB:
Displays the instruction flow and bytecode structure of a PSB file.
```bash
ClannadMobileUnpacker.exe disasm <file.psb>
```
