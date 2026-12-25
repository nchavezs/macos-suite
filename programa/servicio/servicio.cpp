// El servicio de macOS Suite: mantiene los mods puestos mientras está en marcha. Pararlo
// los quita de todos los programas, y arrancarlo los vuelve a poner.
//
// En un programa solo puede haber un motor de Windhawk (GPL-3.0): el segundo espera a que
// el primero se vaya. Por eso, con Windhawk abierto los mods van en el suyo, como uno más
// de los que tenga, y si no, en el propio. Si Windhawk se abre o se cierra, se cambia.
#define NOMINMAX
#define UNICODE
#define _UNICODE
#include <windows.h>
#include <wtsapi32.h>
#include <tlhelp32.h>
#include <stdlib.h>
#include <algorithm>
#include <filesystem>
#include <map>
#include <string>
#include <utility>
#include <vector>

constexpr wchar_t kName[] = L"macOSSuite";
constexpr wchar_t kSuite[] = L"SOFTWARE\\macOS Suite";
constexpr wchar_t kMods[] = L"SOFTWARE\\macOS Suite\\Engine\\Mods";
constexpr wchar_t kWindhawkMods[] = L"SOFTWARE\\Windhawk\\Engine\\Mods";

SERVICE_STATUS_HANDLE g_status;
HANDLE g_stop, g_session;
void Report(DWORD state, DWORD error = NO_ERROR, DWORD wait = 0) {
    static DWORD check = 1;
    SERVICE_STATUS s{SERVICE_WIN32_OWN_PROCESS, state};
    s.dwWin32ExitCode = error;
    s.dwWaitHint = wait;
    if (state != SERVICE_START_PENDING) s.dwControlsAccepted = SERVICE_ACCEPT_STOP | SERVICE_ACCEPT_SHUTDOWN;
    if (state == SERVICE_RUNNING) s.dwControlsAccepted |= SERVICE_ACCEPT_SESSIONCHANGE;
    s.dwCheckPoint = state == SERVICE_RUNNING || state == SERVICE_STOPPED ? 0 : check++;
    SetServiceStatus(g_status, &s);
}

DWORD WINAPI Control(DWORD control, DWORD event, void*, void*) {
    if (control == SERVICE_CONTROL_STOP || control == SERVICE_CONTROL_SHUTDOWN) {
        Report(SERVICE_STOP_PENDING, NO_ERROR, 30000);
        SetEvent(g_stop);
    } else if (control == SERVICE_CONTROL_SESSIONCHANGE) {
        if (event == WTS_SESSION_LOGON || event == WTS_SESSION_LOGOFF) {
            SetEvent(g_session);
        }
    } else if (control != SERVICE_CONTROL_INTERROGATE) {
        return ERROR_CALL_NOT_IMPLEMENTED;
    }
    return NO_ERROR;
}

struct Engine {
    HMODULE dll = nullptr;
    HANDLE(*start)() = nullptr;
    BOOL(*scan)(HANDLE) = nullptr;
    BOOL(*end)(HANDLE) = nullptr;
    BOOL(*users)(HANDLE) = nullptr;
    HANDLE session = nullptr;

    bool Load() {
        wchar_t path[MAX_PATH];
        const DWORD n = GetModuleFileNameW(nullptr, path, MAX_PATH);
        if (!n || n >= MAX_PATH) return false;
        std::wstring file(path);
        file.resize(file.rfind(L'\\') + 1);
        file += L"Motor\\2.0.0\\64\\macsuite-engine.dll";
        dll = LoadLibraryExW(file.c_str(), nullptr, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (!dll) return false;
        auto get = [&](auto& f, const char* name) { return (*(void**)&f = (void*)GetProcAddress(dll, name)) != nullptr; };
        if (!get(start, "GlobalHookSessionStart") || !get(scan, "GlobalHookSessionHandleNewProcesses") ||
            !get(end, "GlobalHookSessionEnd") || !get(users, "GlobalHookSessionRecordSessionUsers")) {
            SetLastError(ERROR_PROC_NOT_FOUND);
            return false;
        }
        session = start();
        if (!session) SetLastError(ERROR_SERVICE_SPECIFIC_ERROR);
        return session != nullptr;
    }
};

std::wstring ReadText(HKEY root, std::wstring const& key, const wchar_t* name) {
    wchar_t text[4096];
    DWORD size = sizeof(text);
    return RegGetValueW(root, key.c_str(), name, RRF_RT_REG_SZ, nullptr, text, &size) ? L"" : text;
}

std::vector<std::wstring> ModIds() {
    std::vector<std::wstring> ids;
    HKEY mods;
    if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, kMods, 0, KEY_READ, &mods)) return ids;
    wchar_t name[256];
    for (DWORD i = 0, n = 256; !RegEnumKeyExW(mods, i, name, &n, nullptr, nullptr, nullptr, nullptr); i++, n = 256) ids.push_back(name);
    RegCloseKey(mods);
    return ids;
}

// La marca que hace que un motor relea los ajustes de un mod.
void Mark(std::wstring const& mod) {
    HKEY key;
    if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, mod.c_str(), 0, KEY_QUERY_VALUE | KEY_SET_VALUE, &key)) return;
    DWORD mark = 0, size = sizeof(mark);
    RegQueryValueExW(key, L"SettingsChangeTime", nullptr, nullptr, (BYTE*)&mark, &size);
    FILETIME now;
    GetSystemTimeAsFileTime(&now);
    const ULONGLONG ticks = ((ULONGLONG)now.dwHighDateTime << 32) | now.dwLowDateTime;
    mark = std::max(mark + 1, (DWORD)((ticks - 116444736000000000ULL) / 10000000ULL)) & 0x7FFFFFFF;
    RegSetValueExW(key, L"SettingsChangeTime", 0, REG_DWORD, (BYTE const*)&mark, sizeof(mark));
    RegCloseKey(key);
}

// Deja en `to` los mismos valores que en `from`. Los de `skip` no se tocan.
void CopyValues(std::wstring const& from, std::wstring const& to, std::vector<std::wstring> const& skip = {}) {
    HKEY a, b;
    if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, from.c_str(), 0, KEY_READ, &a)) return;
    if (!RegCreateKeyExW(HKEY_LOCAL_MACHINE, to.c_str(), 0, nullptr, 0, KEY_READ | KEY_WRITE, nullptr, &b, nullptr)) {
        auto skipped = [&](const wchar_t* n) { return std::any_of(skip.begin(), skip.end(), [&](auto const& x) { return !_wcsicmp(x.c_str(), n); }); };
        std::vector<wchar_t> name(16384);
        std::vector<BYTE> data(65536);
        std::vector<std::wstring> gone;
        for (DWORD i = 0, n = 16384; !RegEnumValueW(b, i, name.data(), &n, nullptr, nullptr, nullptr, nullptr); i++, n = 16384) {
            if (!skipped(name.data()) && RegQueryValueExW(a, name.data(), nullptr, nullptr, nullptr, nullptr)) gone.push_back(name.data());
        }
        for (auto const& g : gone) RegDeleteValueW(b, g.c_str());
        for (DWORD i = 0;; i++) {
            DWORD n = 16384, size = 65536, type;
            const LSTATUS r = RegEnumValueW(a, i, name.data(), &n, nullptr, &type, data.data(), &size);
            if (r == ERROR_NO_MORE_ITEMS) break;
            if (r == ERROR_SUCCESS && !skipped(name.data())) RegSetValueExW(b, name.data(), 0, type, data.data(), size);
        }
        RegCloseKey(b);
    }
    RegCloseKey(a);
}

void SetDisabled(std::wstring const& mod, DWORD disabled) {
    HKEY key;
    if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, mod.c_str(), 0, KEY_SET_VALUE, &key)) return;
    RegSetValueExW(key, L"Disabled", 0, REG_DWORD, (BYTE const*)&disabled, sizeof(disabled));
    RegCloseKey(key);
}

// Los mods con interruptor lo llevan entre sus ajustes, que es lo que un usuario puede cambiar.
bool Enabled(std::wstring const& id) {
    DWORD on = 1, size = sizeof(on);
    RegGetValueW(HKEY_LOCAL_MACHINE, (std::wstring(kMods) + L"\\" + id + L"\\Settings").c_str(), L"suite.enabled", RRF_RT_REG_DWORD, nullptr, &on, &size);
    return on != 0;
}

std::filesystem::path ProgramData() {
    wchar_t path[MAX_PATH];
    const DWORD n = GetEnvironmentVariableW(L"ProgramData", path, MAX_PATH);
    return n && n < MAX_PATH ? path : L"C:\\ProgramData";
}

// Los mods puestos en Windhawk: sus archivos (compilados para su motor), datos y ajustes.
class Guest {
    bool m_in = false;
public:
    void Enter() {
        namespace fs = std::filesystem;
        const fs::path from = ProgramData() / L"macOS Suite\\Engine\\ConWindhawk", to = ProgramData() / L"Windhawk\\Engine\\Mods";
        for (auto const& id : ModIds()) {
            const std::wstring own = std::wstring(kMods) + L"\\" + id, there = std::wstring(kWindhawkMods) + L"\\" + id;
            const std::wstring file = ReadText(HKEY_LOCAL_MACHINE, own, L"LibraryFileName");
            bool ready = !file.empty();
            for (const wchar_t* bits : {L"64", L"32"}) {
                std::error_code ec;
                if (!fs::exists(from / bits / file, ec)) {
                    if (bits[0] == L'6') ready = false;  // los hay solo de 64 bits
                    continue;
                }
                fs::create_directories(to / bits, ec);
                for (fs::path const& name : {fs::path(file), fs::path(L"libc++.whl"), fs::path(L"libunwind.whl")}) {
                    if (fs::exists(to / bits / name, ec)) continue;
                    fs::copy_file(from / bits / name, to / bits / name, ec);
                    if (ec) ready = false;
                }
            }
            if (!ready) continue;
            CopyValues(own + L"\\Settings", there + L"\\Settings");
            CopyValues(own, there, {L"Disabled"});
            SetDisabled(there, !Enabled(id));
        }
        m_in = true;
    }
    void Settings(std::wstring const& id) {
        if (!m_in) return;
        const std::wstring there = std::wstring(kWindhawkMods) + L"\\" + id;
        CopyValues(std::wstring(kMods) + L"\\" + id + L"\\Settings", there + L"\\Settings");
        SetDisabled(there, !Enabled(id));
        Mark(there);
    }
    void Leave() {
        for (auto const& id : ModIds()) SetDisabled(std::wstring(kWindhawkMods) + L"\\" + id, 1);
        Sleep(1200);  // Windhawk takes a moment to look: started again before that, it saw no change
        m_in = false;
    }
};

// El motor propio va en otro proceso: los programas sueltan los mods cuando ese proceso acaba.
class Own {
    HANDLE m_process = nullptr, m_quit = nullptr, m_users = nullptr;
public:
    bool Start() {
        SECURITY_ATTRIBUTES inherit{sizeof(inherit), nullptr, TRUE};
        m_quit = CreateEventW(&inherit, TRUE, FALSE, nullptr);
        m_users = CreateEventW(&inherit, FALSE, FALSE, nullptr);
        wchar_t path[MAX_PATH];
        const DWORD n = GetModuleFileNameW(nullptr, path, MAX_PATH);
        if (!m_quit || !m_users || !n || n >= MAX_PATH) return false;
        std::wstring command = L"\"" + std::wstring(path) + L"\" --motor " + std::to_wstring((ULONGLONG)m_quit) + L" " +
                               std::to_wstring((ULONGLONG)m_users);
        STARTUPINFOW start{sizeof(start)};
        PROCESS_INFORMATION info{};
        if (!CreateProcessW(path, command.data(), nullptr, nullptr, TRUE, CREATE_NO_WINDOW, nullptr, nullptr, &start, &info)) return false;
        CloseHandle(info.hThread);
        m_process = info.hProcess;
        return true;
    }
    bool Alive() const { return m_process && WaitForSingleObject(m_process, 0) == WAIT_TIMEOUT; }
    void SessionsChanged() { if (m_users) SetEvent(m_users); }
    void Stop() {
        if (m_process) {
            SetEvent(m_quit);
            if (WaitForSingleObject(m_process, 25000) == WAIT_TIMEOUT) TerminateProcess(m_process, 1);
            CloseHandle(m_process);
        }
        if (m_quit) CloseHandle(m_quit);
        if (m_users) CloseHandle(m_users);
        m_process = m_quit = m_users = nullptr;
    }
};

// El servicio de Windhawk: si está, y si va a arrancar solo.
class WindhawkService {
    SC_HANDLE m_manager = OpenSCManagerW(nullptr, nullptr, SC_MANAGER_CONNECT);
public:
    ~WindhawkService() { if (m_manager) CloseServiceHandle(m_manager); }
    bool Running(bool* starts = nullptr) const {
        SC_HANDLE service = m_manager ? OpenServiceW(m_manager, L"Windhawk", SERVICE_QUERY_STATUS | SERVICE_QUERY_CONFIG) : nullptr;
        if (!service) return false;
        SERVICE_STATUS status{};
        QueryServiceStatus(service, &status);
        if (starts) {
            BYTE buffer[8192];
            DWORD size;
            *starts = QueryServiceConfigW(service, (QUERY_SERVICE_CONFIGW*)buffer, sizeof(buffer), &size) &&
                      ((QUERY_SERVICE_CONFIGW*)buffer)->dwStartType == SERVICE_AUTO_START;
        }
        CloseServiceHandle(service);
        return status.dwCurrentState == SERVICE_RUNNING || status.dwCurrentState == SERVICE_START_PENDING;
    }
};

// La ventana de ajustes escribe solo en la clave Settings de cada mod, lo único que
// un usuario puede cambiar. El motor espera además una marca al lado, que va aquí.
class SettingsWatch {
    struct Mod { HKEY settings = nullptr; HANDLE changed = nullptr; ULONGLONG due = 0; };
    std::map<std::wstring, Mod> m_mods;

    static void Arm(Mod const& mod) {
        RegNotifyChangeKeyValue(mod.settings, TRUE, REG_NOTIFY_CHANGE_NAME | REG_NOTIFY_CHANGE_LAST_SET | REG_NOTIFY_THREAD_AGNOSTIC,
                                mod.changed, TRUE);
    }

public:
    SettingsWatch() {
        HKEY mods;
        if (RegOpenKeyExW(HKEY_LOCAL_MACHINE, kMods, 0, KEY_READ, &mods)) return;
        wchar_t name[256];
        for (DWORD i = 0, n = 256; !RegEnumKeyExW(mods, i, name, &n, nullptr, nullptr, nullptr, nullptr); i++, n = 256) {
            Mod mod;
            if (RegOpenKeyExW(mods, (std::wstring(name) + L"\\Settings").c_str(), 0, KEY_READ, &mod.settings)) continue;
            mod.changed = CreateEventW(nullptr, FALSE, FALSE, nullptr);
            Arm(mod);
            m_mods.emplace(name, mod);
        }
        RegCloseKey(mods);
    }
    ~SettingsWatch() {
        for (auto& [name, mod] : m_mods) {
            RegCloseKey(mod.settings);
            CloseHandle(mod.changed);
        }
    }
    std::vector<HANDLE> Events() const {
        std::vector<HANDLE> all;
        for (auto const& [name, mod] : m_mods) all.push_back(mod.changed);
        return all;
    }
    void Changed(HANDLE event) {
        for (auto& [name, mod] : m_mods) {
            if (mod.changed != event) continue;
            Arm(mod);
            mod.due = GetTickCount64() + 30;  // varios cambios seguidos, un solo aviso
        }
    }
    bool Pending() const {
        return std::any_of(m_mods.begin(), m_mods.end(), [](auto const& m) { return m.second.due != 0; });
    }
    void Tell(Guest& guest) {
        for (auto& [name, mod] : m_mods) {
            if (!mod.due || GetTickCount64() < mod.due) continue;
            mod.due = 0;
            SetDisabled(std::wstring(kMods) + L"\\" + name, !Enabled(name));
            Mark(std::wstring(kMods) + L"\\" + name);
            guest.Settings(name);
        }
    }
};

void DebugPrivilege() {
    HANDLE token;
    if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, &token)) return;
    TOKEN_PRIVILEGES p{1};
    p.Privileges[0].Attributes = SE_PRIVILEGE_ENABLED;
    if (LookupPrivilegeValueW(nullptr, SE_DEBUG_NAME, &p.Privileges[0].Luid)) {
        AdjustTokenPrivileges(token, FALSE, &p, 0, nullptr, nullptr);
    }
    CloseHandle(token);
}

void WINAPI Main(DWORD, wchar_t**) {
    g_status = RegisterServiceCtrlHandlerExW(kName, Control, nullptr);
    if (!g_status) return;
    Report(SERVICE_START_PENDING, NO_ERROR, 10000);
    g_stop = CreateEventW(nullptr, TRUE, FALSE, nullptr);
    g_session = CreateEventW(nullptr, FALSE, FALSE, nullptr);
    if (!g_stop || !g_session) {
        Report(SERVICE_STOPPED, GetLastError());
        return;
    }
    Report(SERVICE_RUNNING);
    WindhawkService windhawk;
    // Al encender el equipo arrancan los dos: se espera al suyo, para no poner y quitar.
    bool starts = false;
    if (GetTickCount64() < 5 * 60 * 1000 && !windhawk.Running(&starts) && starts) {
        for (int i = 0; i < 60 && !windhawk.Running(); i++) {
            if (WaitForSingleObject(g_stop, 500) == WAIT_OBJECT_0) break;
        }
    }
    for (auto const& id : ModIds()) SetDisabled(std::wstring(kMods) + L"\\" + id, !Enabled(id));
    Guest guest;
    Own own;
    enum { None, WithWindhawk, Alone } mode = None;
    ULONGLONG nextTry = 0;
    DWORD error = NO_ERROR;
    {
        SettingsWatch settings;
        std::vector<HANDLE> events{g_stop, g_session};
        for (HANDLE e : settings.Events()) events.push_back(e);
        for (;;) {
            const auto want = windhawk.Running() ? WithWindhawk : Alone;
            if (mode != want) {
                if (mode == Alone) own.Stop();
                if (mode == WithWindhawk) guest.Leave();
                mode = want;
                nextTry = 0;
                if (mode == WithWindhawk) guest.Enter();
                const DWORD with = mode == WithWindhawk;
                RegSetKeyValueW(HKEY_LOCAL_MACHINE, kSuite, L"ConWindhawk", REG_DWORD, &with, sizeof(with));
            }
            if (mode == Alone && !own.Alive() && GetTickCount64() >= nextTry) {
                own.Stop();
                if (!own.Start()) { error = GetLastError(); break; }
                nextTry = GetTickCount64() + 30000;  // si acaba solo, no insistir sin parar
            }
            const DWORD r = WaitForMultipleObjects((DWORD)events.size(), events.data(), FALSE, settings.Pending() ? 15 : 1000);
            if (r == WAIT_OBJECT_0 || r == WAIT_FAILED) break;
            if (r == WAIT_OBJECT_0 + 1) own.SessionsChanged();
            else if (r != WAIT_TIMEOUT && r < WAIT_OBJECT_0 + events.size()) settings.Changed(events[r - WAIT_OBJECT_0]);
            settings.Tell(guest);
        }
    }
    Report(SERVICE_STOP_PENDING, NO_ERROR, 30000);
    if (mode == WithWindhawk) guest.Leave();
    own.Stop();
    Report(SERVICE_STOPPED, error);
}

// El proceso del motor propio. Acaba cuando se lo pide el servicio, o si el servicio desaparece.
int RunEngine(HANDLE quit, HANDLE users) {
    DebugPrivilege();
    DWORD parent = 0;
    if (HANDLE all = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0); all != INVALID_HANDLE_VALUE) {
        PROCESSENTRY32W p{sizeof(p)};
        for (BOOL ok = Process32FirstW(all, &p); ok; ok = Process32NextW(all, &p)) {
            if (p.th32ProcessID == GetCurrentProcessId()) parent = p.th32ParentProcessID;
        }
        CloseHandle(all);
    }
    HANDLE service = OpenProcess(SYNCHRONIZE, FALSE, parent);
    Engine engine;
    if (!service || !engine.Load()) return 1;
    engine.scan(engine.session);
    engine.users(engine.session);
    HANDLE events[] = {quit, service, users};
    for (;;) {
        const DWORD r = WaitForMultipleObjects(3, events, FALSE, 1000);
        if (r == WAIT_OBJECT_0 || r == WAIT_OBJECT_0 + 1 || r == WAIT_FAILED) break;
        if (r == WAIT_OBJECT_0 + 2) engine.users(engine.session);
        engine.scan(engine.session);
    }
    engine.end(engine.session);
    return 0;
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, wchar_t*, int) {
    SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (__argc == 4 && !wcscmp(__wargv[1], L"--motor")) {
        return RunEngine((HANDLE)_wcstoui64(__wargv[2], nullptr, 10), (HANDLE)_wcstoui64(__wargv[3], nullptr, 10));
    }
    SERVICE_TABLE_ENTRYW table[] = {{(wchar_t*)kName, Main}, {}};
    return StartServiceCtrlDispatcherW(table) ? 0 : (int)GetLastError();
}
