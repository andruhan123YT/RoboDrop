// RoboDropShell.cpp - DragDropHandler for right-button drag & drop.
//
// The DLL does the bare minimum inside Explorer: show the menu items and
// launch RoboMove.exe. All real work (window, progress, robocopy) happens
// in a separate process, so a bug in our logic cannot take Explorer down.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shlobj.h>
#include <shellapi.h>
#include <shlwapi.h>
#include <strsafe.h>
#include <new>

// {7B2E9C41-5D3A-4F18-9A6C-2E4B8D7F1C05}
static const GUID CLSID_RoboDrop =
{ 0x7b2e9c41, 0x5d3a, 0x4f18, { 0x9a, 0x6c, 0x2e, 0x4b, 0x8d, 0x7f, 0x1c, 0x05 } };

static const wchar_t* kClsidStr = L"{7B2E9C41-5D3A-4F18-9A6C-2E4B8D7F1C05}";
static const wchar_t* kName     = L"RoboDrop Shell Extension";

static HINSTANCE g_hInst = NULL;
static LONG      g_cRef  = 0;
static bool GetExePath(wchar_t* out, size_t cch)
{
    wchar_t dll[MAX_PATH];
    if (!GetModuleFileNameW(g_hInst, dll, MAX_PATH)) return false;
    wchar_t* slash = wcsrchr(dll, L'\\');
    if (!slash) return false;
    *slash = 0;
    return SUCCEEDED(StringCchPrintfW(out, cch, L"%s\\RoboMove.exe", dll));
}

class CRoboDrop : public IShellExtInit, public IContextMenu
{
    LONG   m_cRef;
    HDROP  m_hDrop;
    wchar_t m_dst[MAX_PATH];

public:
    CRoboDrop() : m_cRef(1), m_hDrop(NULL) { m_dst[0] = 0; InterlockedIncrement(&g_cRef); }
    ~CRoboDrop()
    {
        if (m_hDrop) { GlobalFree((HGLOBAL)m_hDrop); m_hDrop = NULL; }
        InterlockedDecrement(&g_cRef);
    }

    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv)
    {
        if (!ppv) return E_POINTER;
        *ppv = NULL;
        if (riid == IID_IUnknown || riid == IID_IShellExtInit)
            *ppv = static_cast<IShellExtInit*>(this);
        else if (riid == IID_IContextMenu)
            *ppv = static_cast<IContextMenu*>(this);
        else return E_NOINTERFACE;
        AddRef();
        return S_OK;
    }
    IFACEMETHODIMP_(ULONG) AddRef() { return InterlockedIncrement(&m_cRef); }
    IFACEMETHODIMP_(ULONG) Release()
    {
        ULONG c = InterlockedDecrement(&m_cRef);
        if (c == 0) delete this;
        return c;
    }

    IFACEMETHODIMP Initialize(PCIDLIST_ABSOLUTE pidlFolder, IDataObject* pdtobj, HKEY)
    {
        if (!pidlFolder || !pdtobj) return E_INVALIDARG;
        if (!SHGetPathFromIDListW(pidlFolder, m_dst)) return E_FAIL;

        FORMATETC fe = { CF_HDROP, NULL, DVASPECT_CONTENT, -1, TYMED_HGLOBAL };
        STGMEDIUM stg;
        HRESULT hr = pdtobj->GetData(&fe, &stg);
        if (FAILED(hr)) return E_FAIL;

        HDROP hDrop = (HDROP)GlobalLock(stg.hGlobal);
        if (!hDrop) { ReleaseStgMedium(&stg); return E_FAIL; }

        UINT n = DragQueryFileW(hDrop, 0xFFFFFFFF, NULL, 0);
        if (n == 0) { GlobalUnlock(stg.hGlobal); ReleaseStgMedium(&stg); return E_FAIL; }

        SIZE_T sz = GlobalSize(stg.hGlobal);
        HGLOBAL copy = GlobalAlloc(GMEM_FIXED, sz);
        if (copy) { memcpy(copy, hDrop, sz); m_hDrop = (HDROP)copy; }

        GlobalUnlock(stg.hGlobal);
        ReleaseStgMedium(&stg);
        return m_hDrop ? S_OK : E_OUTOFMEMORY;
    }

    IFACEMETHODIMP QueryContextMenu(HMENU hMenu, UINT indexMenu, UINT idCmdFirst, UINT, UINT uFlags)
    {
        if (uFlags & CMF_DEFAULTONLY) return MAKE_HRESULT(SEVERITY_SUCCESS, 0, 0);
        if (!m_hDrop) return MAKE_HRESULT(SEVERITY_SUCCESS, 0, 0);

        InsertMenuW(hMenu, indexMenu,   MF_BYPOSITION | MF_SEPARATOR, 0, NULL);
        InsertMenuW(hMenu, indexMenu+1, MF_BYPOSITION | MF_STRING, idCmdFirst + 0,
                    L"Move here (RoboDrop)");
        InsertMenuW(hMenu, indexMenu+2, MF_BYPOSITION | MF_STRING, idCmdFirst + 1,
                    L"Copy here (RoboDrop)");

        return MAKE_HRESULT(SEVERITY_SUCCESS, 0, 2);
    }

    IFACEMETHODIMP InvokeCommand(CMINVOKECOMMANDINFO* pici)
    {
        if (!pici) return E_INVALIDARG;
        if (HIWORD(pici->lpVerb) != 0) return E_FAIL; // by ID only
        UINT id = LOWORD(pici->lpVerb);
        if (id > 1) return E_FAIL;
        return Launch(id == 0);
    }

    IFACEMETHODIMP GetCommandString(UINT_PTR idCmd, UINT uType, UINT*, LPSTR pszName, UINT cchMax)
    {
        if (uType == GCS_HELPTEXTW && idCmd <= 1)
        {
            const wchar_t* s = (idCmd == 0)
                ? L"Fast multi-threaded move (robocopy)"
                : L"Fast multi-threaded copy (robocopy)";
            return StringCchCopyW((wchar_t*)pszName, cchMax, s);
        }
        return E_INVALIDARG;
    }

private:
    HRESULT Launch(bool move)
    {
        wchar_t exe[MAX_PATH];
        if (!GetExePath(exe, MAX_PATH)) return E_FAIL;
        if (GetFileAttributesW(exe) == INVALID_FILE_ATTRIBUTES)
        {
            MessageBoxW(NULL, L"RoboMove.exe was not found next to the shell extension.",
                        L"RoboDrop", MB_OK | MB_ICONERROR);
            return E_FAIL;
        }

        UINT n = DragQueryFileW(m_hDrop, 0xFFFFFFFF, NULL, 0);
        if (n == 0) return E_FAIL;

        SIZE_T cap = 1024 + (SIZE_T)n * (MAX_PATH * 2 + 8);
        wchar_t* cmd = (wchar_t*)LocalAlloc(LPTR, cap * sizeof(wchar_t));
        if (!cmd) return E_OUTOFMEMORY;

        StringCchPrintfW(cmd, cap, L"\"%s\" --dst \"%s\" %s --src",
                         exe, m_dst, move ? L"--move" : L"--copy");

        for (UINT i = 0; i < n; i++)
        {
            wchar_t path[MAX_PATH];
            if (DragQueryFileW(m_hDrop, i, path, MAX_PATH))
            {
                StringCchCatW(cmd, cap, L" \"");
                StringCchCatW(cmd, cap, path);
                StringCchCatW(cmd, cap, L"\"");
            }
        }

        STARTUPINFOW si = { sizeof(si) };
        PROCESS_INFORMATION pi = { 0 };
        BOOL ok = CreateProcessW(NULL, cmd, NULL, NULL, FALSE,
                                 CREATE_UNICODE_ENVIRONMENT, NULL, NULL, &si, &pi);
        if (ok) { CloseHandle(pi.hThread); CloseHandle(pi.hProcess); }
        LocalFree(cmd);
        return ok ? S_OK : E_FAIL;
    }
};

// ---------- class factory ----------

class CFactory : public IClassFactory
{
    LONG m_cRef;
public:
    CFactory() : m_cRef(1) { InterlockedIncrement(&g_cRef); }
    ~CFactory() { InterlockedDecrement(&g_cRef); }

    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv)
    {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IClassFactory)
        {
            *ppv = static_cast<IClassFactory*>(this);
            AddRef();
            return S_OK;
        }
        *ppv = NULL;
        return E_NOINTERFACE;
    }
    IFACEMETHODIMP_(ULONG) AddRef() { return InterlockedIncrement(&m_cRef); }
    IFACEMETHODIMP_(ULONG) Release()
    {
        ULONG c = InterlockedDecrement(&m_cRef);
        if (c == 0) delete this;
        return c;
    }

    IFACEMETHODIMP CreateInstance(IUnknown* pOuter, REFIID riid, void** ppv)
    {
        if (pOuter) return CLASS_E_NOAGGREGATION;
        CRoboDrop* p = new (std::nothrow) CRoboDrop();
        if (!p) return E_OUTOFMEMORY;
        HRESULT hr = p->QueryInterface(riid, ppv);
        p->Release();
        return hr;
    }
    IFACEMETHODIMP LockServer(BOOL fLock)
    {
        if (fLock) InterlockedIncrement(&g_cRef); else InterlockedDecrement(&g_cRef);
        return S_OK;
    }
};

STDAPI DllGetClassObject(REFCLSID rclsid, REFIID riid, void** ppv)
{
    if (rclsid != CLSID_RoboDrop) return CLASS_E_CLASSNOTAVAILABLE;
    CFactory* f = new (std::nothrow) CFactory();
    if (!f) return E_OUTOFMEMORY;
    HRESULT hr = f->QueryInterface(riid, ppv);
    f->Release();
    return hr;
}

STDAPI DllCanUnloadNow() { return g_cRef == 0 ? S_OK : S_FALSE; }

static LONG SetKeyValue(HKEY root, const wchar_t* sub, const wchar_t* name, const wchar_t* val)
{
    HKEY k;
    LONG r = RegCreateKeyExW(root, sub, 0, NULL, 0, KEY_WRITE, NULL, &k, NULL);
    if (r != ERROR_SUCCESS) return r;
    r = RegSetValueExW(k, name, 0, REG_SZ, (const BYTE*)val,
                       (DWORD)((wcslen(val) + 1) * sizeof(wchar_t)));
    RegCloseKey(k);
    return r;
}

// Shared by HKCU (per-user) and HKLM (all-users) registration.
static HRESULT RegisterUnder(HKEY root)
{
    wchar_t dll[MAX_PATH];
    if (!GetModuleFileNameW(g_hInst, dll, MAX_PATH)) return E_FAIL;

    wchar_t key[512];
    StringCchPrintfW(key, 512, L"Software\\Classes\\CLSID\\%s", kClsidStr);
    if (SetKeyValue(root, key, NULL, kName) != ERROR_SUCCESS) return E_ACCESSDENIED;

    StringCchPrintfW(key, 512, L"Software\\Classes\\CLSID\\%s\\InprocServer32", kClsidStr);
    if (SetKeyValue(root, key, NULL, dll) != ERROR_SUCCESS) return E_ACCESSDENIED;
    SetKeyValue(root, key, L"ThreadingModel", L"Apartment");

    // Right-drag handler: folders, folder background and drives.
    SetKeyValue(root, L"Software\\Classes\\Directory\\shellex\\DragDropHandlers\\RoboDrop",
                NULL, kClsidStr);
    SetKeyValue(root, L"Software\\Classes\\Directory\\Background\\shellex\\DragDropHandlers\\RoboDrop",
                NULL, kClsidStr);
    SetKeyValue(root, L"Software\\Classes\\Drive\\shellex\\DragDropHandlers\\RoboDrop",
                NULL, kClsidStr);

    // All-users installs must also pass the shell's "approved extensions" check.
    if (root == HKEY_LOCAL_MACHINE)
    {
        SetKeyValue(HKEY_LOCAL_MACHINE,
            L"SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Shell Extensions\\Approved",
            kClsidStr, kName);
    }

    SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, NULL, NULL);
    return S_OK;
}

static HRESULT UnregisterUnder(HKEY root)
{
    RegDeleteTreeW(root, L"Software\\Classes\\Directory\\shellex\\DragDropHandlers\\RoboDrop");
    RegDeleteTreeW(root, L"Software\\Classes\\Directory\\Background\\shellex\\DragDropHandlers\\RoboDrop");
    RegDeleteTreeW(root, L"Software\\Classes\\Drive\\shellex\\DragDropHandlers\\RoboDrop");

    wchar_t key[512];
    StringCchPrintfW(key, 512, L"Software\\Classes\\CLSID\\%s", kClsidStr);
    RegDeleteTreeW(root, key);

    if (root == HKEY_LOCAL_MACHINE)
    {
        HKEY k;
        if (RegOpenKeyExW(HKEY_LOCAL_MACHINE,
                L"SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Shell Extensions\\Approved",
                0, KEY_WRITE, &k) == ERROR_SUCCESS)
        {
            RegDeleteValueW(k, kClsidStr);
            RegCloseKey(k);
        }
    }

    SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, NULL, NULL);
    return S_OK;
}

// Default: per-user, no admin rights required.
STDAPI DllRegisterServer()   { return RegisterUnder(HKEY_CURRENT_USER); }
STDAPI DllUnregisterServer() { return UnregisterUnder(HKEY_CURRENT_USER); }

// regsvr32 /i:user   RoboDropShell.dll  -> per-user
// regsvr32 /i:machine RoboDropShell.dll -> all users (needs elevation)
STDAPI DllInstall(BOOL bInstall, LPCWSTR pszCmdLine)
{
    HKEY root = HKEY_CURRENT_USER;
    if (pszCmdLine && (_wcsicmp(pszCmdLine, L"machine") == 0 ||
                       _wcsicmp(pszCmdLine, L"allusers") == 0))
        root = HKEY_LOCAL_MACHINE;

    return bInstall ? RegisterUnder(root) : UnregisterUnder(root);
}

BOOL WINAPI DllMain(HINSTANCE hInst, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        g_hInst = hInst;
        DisableThreadLibraryCalls(hInst);
    }
    return TRUE;
}
