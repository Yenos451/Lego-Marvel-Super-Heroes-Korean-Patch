#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <unknwn.h>
#include <cstdarg>
#include <cstdio>
#include <cstring>

typedef HRESULT(__cdecl* CreateFX_t)(REFCLSID clsid, IUnknown** pEffect);

static HMODULE g_realXapoFx = nullptr;
static CreateFX_t g_realCreateFX = nullptr;

#ifdef _DEBUG
static void DebugLog(const char* fmt, ...)
{
    FILE* f = nullptr;
    if (fopen_s(&f, "lmsh_kor_debug.log", "a") == 0 && f)
    {
        va_list ap;
        va_start(ap, fmt);
        vfprintf(f, fmt, ap);
        fprintf(f, "\n");
        va_end(ap);
        fclose(f);
    }
}
#else
static inline void DebugLog(const char*, ...) {}
#endif

static void LoadRealXapoFx()
{
    if (g_realXapoFx) return;
    wchar_t sysDir[MAX_PATH] = {};
    UINT len = GetSystemDirectoryW(sysDir, MAX_PATH);
    if (len > 0 && len + 20 < MAX_PATH)
    {
        wcscat_s(sysDir, L"\\XAPOFX1_5.dll");
        g_realXapoFx = LoadLibraryW(sysDir);
        if (g_realXapoFx)
        {
            g_realCreateFX = reinterpret_cast<CreateFX_t>(
                GetProcAddress(g_realXapoFx, "CreateFX")
            );
            DebugLog("[LMSH-KOR] Loaded real XAPOFX1_5.dll (CreateFX=%p)", g_realCreateFX);
        }
        else
        {
            DebugLog("[LMSH-KOR] Failed to load real XAPOFX1_5.dll (err=%lu)", GetLastError());
        }
    }
}

static bool FindTextSection(unsigned char*& outStart, DWORD& outSize, unsigned char*& outBase)
{
    HMODULE exeMod = GetModuleHandleW(nullptr);
    if (!exeMod) return false;

    auto base = reinterpret_cast<unsigned char*>(exeMod);
    auto dos = reinterpret_cast<IMAGE_DOS_HEADER*>(base);
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return false;

    auto nt = reinterpret_cast<IMAGE_NT_HEADERS32*>(base + dos->e_lfanew);
    if (nt->Signature != IMAGE_NT_SIGNATURE) return false;

    auto sec = IMAGE_FIRST_SECTION(nt);
    for (WORD i = 0; i < nt->FileHeader.NumberOfSections; ++i, ++sec)
    {
        if (memcmp(sec->Name, ".text", 5) == 0)
        {
            outStart = base + sec->VirtualAddress;
            outSize = sec->Misc.VirtualSize;
            outBase = base;
            return true;
        }
    }
    return false;
}

// Patch 1: Enable non-destructive PATCH.DAT override in LEGOMARVEL.exe's ArchiveMount:
//   80 BE B0 00 00 00 00    cmp byte ptr [esi+0B0h], 0
//   BB xx xx xx xx          mov ebx, offset ""
//   74 05                   je  +5           <-- patched to EB 05 (jmp +5)
//   BB yy yy yy yy          mov ebx, offset "upd:\\"
// Skips the console-only "upd:\\" prefix so the engine natively mounts PATCH.DAT before GAME.DAT.
static bool EnablePatchDatOverride()
{
    unsigned char* start = nullptr;
    unsigned char* base = nullptr;
    DWORD size = 0;
    if (!FindTextSection(start, size, base) || size < 20) return false;

    for (DWORD off = 0; off <= size - 19; ++off)
    {
        unsigned char* p = start + off;
        if (p[0] == 0x80 && p[1] == 0xBE && p[2] == 0xB0 && p[3] == 0x00 &&
            p[4] == 0x00 && p[5] == 0x00 && p[6] == 0x00 &&
            p[7] == 0xBB &&
            p[12] == 0x74 && p[13] == 0x05 &&
            p[14] == 0xBB)
        {
            DWORD strAddr = *reinterpret_cast<DWORD*>(p + 15);
            if (!IsBadReadPtr(reinterpret_cast<const void*>(strAddr), 6) &&
                memcmp(reinterpret_cast<const void*>(strAddr), "upd:\\", 5) == 0)
            {
                DWORD oldProt = 0;
                if (VirtualProtect(p + 12, 2, PAGE_EXECUTE_READWRITE, &oldProt))
                {
                    p[12] = 0xEB; // je +5 -> jmp +5
                    VirtualProtect(p + 12, 2, oldProt, &oldProt);
                    FlushInstructionCache(GetCurrentProcess(), p + 12, 2);
                    DebugLog("[LMSH-KOR] Patched upd:\\ bypass @ 0x%08X (base=0x%08X)",
                        reinterpret_cast<DWORD>(p + 12), reinterpret_cast<DWORD>(base));
                    return true;
                }
                DebugLog("[LMSH-KOR] VirtualProtect failed for upd:\\ bypass: err=%lu", GetLastError());
                return false;
            }
        }
    }
    DebugLog("[LMSH-KOR] upd:\\ bypass signature not found");
    return false;
}

// Patch 2: Fix vanilla LEGOMARVEL.exe bug @ 0x00C099D0..0x00C09A3F where startup/new-game
// ignores pcconfig.txt's SubtitlesEnabled and resets in-game subtitles to hardcoded bl=0 (OFF).
static bool FixSubtitlesSettingReset()
{
    unsigned char* start = nullptr;
    unsigned char* base = nullptr;
    DWORD size = 0;
    if (!FindTextSection(start, size, base) || size < 0x70) return false;

    for (DWORD off = 0; off <= size - 0x6A; ++off)
    {
        unsigned char* p = start + off;
        if (p[0x00] == 0x32 && p[0x01] == 0xDB && p[0x02] == 0xE8 &&
            p[0x4E] == 0x88 && p[0x4F] == 0x1D &&
            p[0x59] == 0x8B && p[0x5A] == 0x54 && p[0x5B] == 0x24 && p[0x5C] == 0x08 &&
            p[0x5D] == 0x8B && p[0x5E] == 0x02 &&
            p[0x5F] == 0x84 && p[0x60] == 0xDB &&
            p[0x61] == 0x0F && p[0x62] == 0x95 && p[0x63] == 0xC1 &&
            p[0x64] == 0x88 && p[0x65] == 0x48 && p[0x66] == 0x0C)
        {
            DWORD subAddr = *reinterpret_cast<DWORD*>(p + 0x50);
            DWORD oldProt = 0;
            if (VirtualProtect(p, 0x68, PAGE_EXECUTE_READWRITE, &oldProt))
            {
                // 1. Default subtitles ON (bl = 1) when pcconfig.txt is first created
                p[0x00] = 0xB3;
                p[0x01] = 0x01;

                // 2. Always apply actual pcconfig.txt SubtitlesEnabled ([subAddr]) into (*arg1)->subtitles (+0x0C)
                unsigned char patch[14] = {
                    0xA0,
                    static_cast<unsigned char>(subAddr & 0xFF),
                    static_cast<unsigned char>((subAddr >> 8) & 0xFF),
                    static_cast<unsigned char>((subAddr >> 16) & 0xFF),
                    static_cast<unsigned char>((subAddr >> 24) & 0xFF),
                    0x8B, 0x54, 0x24, 0x08,
                    0x8B, 0x12,
                    0x88, 0x42, 0x0C
                };
                memcpy(p + 0x59, patch, sizeof(patch));

                VirtualProtect(p, 0x68, oldProt, &oldProt);
                FlushInstructionCache(GetCurrentProcess(), p, 0x68);
                DebugLog("[LMSH-KOR] Fixed SubtitlesEnabled reset bug @ 0x%08X (subAddr=0x%08X)",
                    reinterpret_cast<DWORD>(p + 0x59), subAddr);
                return true;
            }
            DebugLog("[LMSH-KOR] VirtualProtect failed for Subtitles fix: err=%lu", GetLastError());
            return false;
        }
    }
    DebugLog("[LMSH-KOR] SubtitlesEnabled reset signature not found");
    return false;
}

// Patch 3: Fix UTF-8 0xAC byte corruption bug in SubtitleDisplay @ 0x008235C6..0x008235E9.
// Vanilla LEGOMARVEL.exe scans subtitle buffers byte-by-byte and overwrites any 0xAC byte
// whose previous byte is not 0xD0 (Russian U+044C) or 0xC3 (Latin U+00EC) with 0x20 (space),
// corrupting 3-byte UTF-8 Hangul ending in 0xAC (e.g. U+B7EC=EB 9F AC, U+B9AC=EB A6 AC)
// into invalid syllables rendered as missing-glyph U+25A1.
// Genuine U+00AC is already converted to space after UTF-8 decoding in 0x00805929 / 0x008060C9.
//   +0x00: 80 39 AC       cmp byte ptr [ecx], 0ACh
//   +0x03: 75 24          jne +24h     <-- patched to EB 24 (jmp +24h)
//   +0x05: 03 F1          add esi, ecx
//   +0x07: 78 17          js  +17h
//   +0x09: 8A 14 3E       mov dl, [esi+edi]
//   +0x0C: 33 C0          xor eax, eax
//   ...
//   +0x20: C6 01 20       mov byte ptr [ecx], 20h
//   +0x23: EB 04          jmp +04h
static bool FixSubtitleUtf8AcBug()
{
    unsigned char* start = nullptr;
    unsigned char* base = nullptr;
    DWORD size = 0;
    if (!FindTextSection(start, size, base) || size < 0x30) return false;

    for (DWORD off = 0; off <= size - 0x26; ++off)
    {
        unsigned char* p = start + off;
        if (p[0x00] == 0x80 && p[0x01] == 0x39 && p[0x02] == 0xAC &&
            p[0x03] == 0x75 && p[0x04] == 0x24 &&
            p[0x05] == 0x03 && p[0x06] == 0xF1 &&
            p[0x07] == 0x78 && p[0x08] == 0x17 &&
            p[0x09] == 0x8A && p[0x0A] == 0x14 && p[0x0B] == 0x3E &&
            p[0x0C] == 0x33 && p[0x0D] == 0xC0 &&
            p[0x20] == 0xC6 && p[0x21] == 0x01 && p[0x22] == 0x20 &&
            p[0x23] == 0xEB && p[0x24] == 0x04)
        {
            DWORD oldProt = 0;
            if (VirtualProtect(p + 0x03, 2, PAGE_EXECUTE_READWRITE, &oldProt))
            {
                p[0x03] = 0xEB; // jne +24h -> jmp +24h (never corrupt UTF-8 0xAC bytes)
                VirtualProtect(p + 0x03, 2, oldProt, &oldProt);
                FlushInstructionCache(GetCurrentProcess(), p + 0x03, 2);
                DebugLog("[LMSH-KOR] Fixed subtitle UTF-8 0xAC corruption @ 0x%08X",
                    reinterpret_cast<DWORD>(p + 0x03));
                return true;
            }
            DebugLog("[LMSH-KOR] VirtualProtect failed for UTF-8 0xAC fix: err=%lu", GetLastError());
            return false;
        }
    }
    DebugLog("[LMSH-KOR] Subtitle UTF-8 0xAC signature not found");
    return false;
}

extern "C" HRESULT __cdecl Proxy_CreateFX(REFCLSID clsid, IUnknown** pEffect)
{
    LoadRealXapoFx();
    if (!g_realCreateFX) return E_FAIL;
    return g_realCreateFX(clsid, pEffect);
}

BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID)
{
    if (fdwReason == DLL_PROCESS_ATTACH)
    {
        DisableThreadLibraryCalls(hinstDLL);
        DebugLog("[LMSH-KOR] XAPOFX1_5 proxy loaded (Debug build)");
        DWORD attr = GetFileAttributesW(L"PATCH.DAT");
        DebugLog("[LMSH-KOR] PATCH.DAT attributes = 0x%08X", attr);
        EnablePatchDatOverride();
        FixSubtitlesSettingReset();
        FixSubtitleUtf8AcBug();
    }
    else if (fdwReason == DLL_PROCESS_DETACH)
    {
        if (g_realXapoFx)
        {
            FreeLibrary(g_realXapoFx);
            g_realXapoFx = nullptr;
        }
    }
    return TRUE;
}
