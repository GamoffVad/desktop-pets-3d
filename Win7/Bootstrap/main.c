// A single x64 Win32 entry point for systems with different inbox CLR versions.
// No runtime or installer is downloaded. Only the small matching WPF installer
// is staged. It reads the uncompressed payload directly from this file.
#define WIN32_LEAN_AND_MEAN
#define UNICODE
#define _UNICODE
#define _WIN32_WINNT 0x0601
#include <windows.h>
#include <shellapi.h>
#include <objbase.h>

enum { CAP = 32768, ID_WIN7 = 101, ID_LATER = 102 };
static WCHAR self[CAP], command[CAP], directory[MAX_PATH], child[MAX_PATH], guid[40];
static OSVERSIONINFOW version;
static STARTUPINFOW startup;
static PROCESS_INFORMATION process;
static BOOL silent;

static DWORD fail(LPCWSTR message) {
    if (!silent) MessageBoxW(NULL, message, L"Установка питомцев", MB_OK | MB_ICONERROR);
    return 1;
}

// All paths used below come from Win32, which does not allow double quotes
// in file names. Preserve the remaining argument string verbatim.
static LPCWSTR arguments(void) {
    LPCWSTR p = GetCommandLineW();
    BOOL quoted = FALSE;
    while (*p == L' ' || *p == L'\t') ++p;
    while (*p) {
        if (*p == L'"') quoted = !quoted;
        if (!quoted && (*p == L' ' || *p == L'\t')) break;
        ++p;
    }
    return p;
}

static BOOL stage(WORD id) {
    HRSRC res = FindResourceW(NULL, MAKEINTRESOURCEW(id), RT_RCDATA);
    DWORD size = res ? SizeofResource(NULL, res) : 0;
    HGLOBAL data = size ? LoadResource(NULL, res) : NULL;
    LPCVOID bytes = data ? LockResource(data) : NULL;
    if (!bytes || size < 4096) return FALSE;
    HANDLE file = CreateFileW(child, GENERIC_WRITE, 0, NULL, CREATE_NEW, FILE_ATTRIBUTE_NORMAL, NULL);
    if (file == INVALID_HANDLE_VALUE) return FALSE;
    DWORD wrote = 0;
    BOOL ok = WriteFile(file, bytes, size, &wrote, NULL) && wrote == size;
    if (!CloseHandle(file)) ok = FALSE;
    if (!ok) DeleteFileW(child);
    return ok;
}

static DWORD run(void) {
    BOOL test = FALSE, use7 = FALSE;
    int count = 0;
    LPWSTR *argv = CommandLineToArgvW(GetCommandLineW(), &count);
    if (argv) {
        for (int i = 1; i < count; ++i) {
            if (lstrcmpW(argv[i], L"--silent") == 0) silent = TRUE;
            if (lstrcmpW(argv[i], L"--test") == 0 && i + 1 < count) test = TRUE;
            if (lstrcmpW(argv[i], L"--win7") == 0) use7 = TRUE;
        }
        LocalFree(argv);
    }
    version.dwOSVersionInfoSize = sizeof(version);
    if (!GetVersionExW(&version) || version.dwMajorVersion < 6 ||
        (version.dwMajorVersion == 6 && version.dwMinorVersion < 1))
        return fail(L"Нужна 64-разрядная Windows 7 или более новая версия Windows.");
    WORD selection = ((version.dwMajorVersion == 6 && version.dwMinorVersion == 1) ||
                      (test && use7)) ? ID_WIN7 : ID_LATER;
    DWORD n = GetModuleFileNameW(NULL, self, CAP);
    if (!n || n >= CAP) return fail(L"Не удалось определить путь к установщику.");
    GUID g;
    DWORD len = GetTempPathW(MAX_PATH, directory);
    if (!len || len + 60 >= MAX_PATH || FAILED(CoCreateGuid(&g)) || !StringFromGUID2(&g, guid, 40))
        return fail(L"Не удалось определить временную папку Windows.");
    lstrcatW(directory, L"Pets-");
    lstrcatW(directory, guid);
    lstrcpyW(child, directory);
    lstrcatW(child, L"\\Setup.exe");
    LPCWSTR tail = arguments();
    if ((DWORD)lstrlenW(child) + n + lstrlenW(tail) + 32 >= CAP)
        return fail(L"Путь слишком длинный. Скопируйте установщик в папку с коротким именем.");
    lstrcpyW(command, L"\"");
    lstrcatW(command, child);
    lstrcatW(command, L"\" --package \"");
    lstrcatW(command, self);
    lstrcatW(command, L"\"");
    lstrcatW(command, tail);
    if (!CreateDirectoryW(directory, NULL))
        return fail(L"Не удалось создать временную папку. Проверьте свободное место и права доступа.");
    if (!stage(selection)) {
        RemoveDirectoryW(directory);
        return fail(L"Не удалось подготовить установку. Проверьте контрольную сумму файла и место на диске.");
    }
    startup.cb = sizeof(startup);
    DWORD status = 1;
    if (CreateProcessW(child, command, NULL, NULL, FALSE, 0, NULL, NULL, &startup, &process)) {
        CloseHandle(process.hThread);
        if (WaitForSingleObject(process.hProcess, INFINITE) == WAIT_OBJECT_0)
            GetExitCodeProcess(process.hProcess, &status);
        CloseHandle(process.hProcess);
    } else {
        status = fail(L"Не удалось запустить программу установки. Проверьте доступ к временной папке Windows.");
    }
    DeleteFileW(child);
    RemoveDirectoryW(directory);
    return status;
}

void WinMainCRTStartup(void) { ExitProcess(run()); }
