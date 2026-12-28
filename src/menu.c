// Rozszerzenie powłoki Windows: pozycja "Claude Code" w menu tła folderu.
// Zwykły wpis w rejestrze nie pozwala ani wybrać miejsca w menu, ani ukryć pozycji na pulpicie.
#define COBJMACROS
#define UNICODE
#define _UNICODE
#include <initguid.h>
#include <windows.h>
#include <shlobj.h>
#include <shellapi.h>

// {E3A94C52-61D7-4B8E-A0F5-2C97B1D8640F}
DEFINE_GUID(CLSID_ClaudeMenu, 0xe3a94c52, 0x61d7, 0x4b8e, 0xa0, 0xf5, 0x2c, 0x97, 0xb1, 0xd8, 0x64, 0x0f);

#define SETTINGS_KEY L"Software\\ClaudeCodeMenu"
#define LABEL L"Claude Code"

static LONG g_refs;
static HBITMAP g_icon; // zapamiętana na czas życia procesu

typedef struct {
    IShellExtInit init;
    IContextMenu menu;
    LONG refs;
    WCHAR folder[32768]; // pusty = nie pokazuj pozycji
} Ext;

#define FROM_MENU(p) CONTAINING_RECORD(p, Ext, menu)

static BOOL ReadSetting(const WCHAR *name, WCHAR *out, DWORD chars) {
    DWORD bytes = chars * sizeof(WCHAR);
    return RegGetValueW(HKEY_CURRENT_USER, SETTINGS_KEY, name, RRF_RT_REG_SZ, NULL, out, &bytes) == ERROR_SUCCESS;
}

static HBITMAP LoadMenuIcon(void) {
    if (g_icon) return g_icon;
    WCHAR path[MAX_PATH];
    if (!ReadSetting(L"Icon", path, MAX_PATH)) return NULL;
    int size = GetSystemMetrics(SM_CXSMICON);
    HICON icon = NULL;
    if (SHDefExtractIconW(path, 0, 0, &icon, NULL, size) != S_OK || !icon) return NULL;

    BITMAPINFO bi = {0};
    bi.bmiHeader.biSize = sizeof(bi.bmiHeader);
    bi.bmiHeader.biWidth = size;
    bi.bmiHeader.biHeight = -size;
    bi.bmiHeader.biPlanes = 1;
    bi.bmiHeader.biBitCount = 32;
    void *bits;
    HDC dc = CreateCompatibleDC(NULL);
    HBITMAP bmp = CreateDIBSection(dc, &bi, DIB_RGB_COLORS, &bits, NULL, 0);
    if (bmp) {
        HGDIOBJ old = SelectObject(dc, bmp);
        DrawIconEx(dc, 0, 0, icon, size, size, 0, NULL, DI_NORMAL);
        GdiFlush();
        SelectObject(dc, old);
        g_icon = bmp;
    }
    DeleteDC(dc);
    DestroyIcon(icon);
    return bmp;
}

// ---- Położenie w menu ----
// Pozycję dodajemy tam, gdzie wskazuje Eksplorator, a na właściwe miejsce przenosimy ją dopiero,
// gdy menu jest kompletne (WM_INITMENUPOPUP). Przeniesienie od razu przesunęłoby pozycje dodawane po nas.
static __thread HHOOK t_hook;
static __thread Ext *t_owner;
static __thread UINT t_id;

static BOOL IsSeparator(HMENU menu, int i) {
    MENUITEMINFOW mi = {sizeof(mi)};
    mi.fMask = MIIM_FTYPE;
    return GetMenuItemInfoW(menu, i, TRUE, &mi) && (mi.fType & MFT_SEPARATOR);
}

static void StopWatching(void) {
    if (t_hook) UnhookWindowsHookEx(t_hook);
    t_hook = NULL;
    t_owner = NULL;
}

// Układ menu: Widok/Sortuj/Odśwież | Dostosuj ten folder | Wklej...
// Własna sekcja zaraz za pierwszą kreską, czyli nad "Dostosuj", niezależnie od języka systemu.
static BOOL MoveItem(HMENU menu) {
    int count = GetMenuItemCount(menu), from = -1, sep = -1;
    for (int i = 0; i < count; i++) {
        if (sep < 0 && IsSeparator(menu, i)) sep = i;
        if (GetMenuItemID(menu, i) == t_id && !IsSeparator(menu, i)) { from = i; break; }
    }
    if (from < 0) return FALSE;
    if (sep < 0 || sep + 1 == from) return TRUE;
    MENUITEMINFOW mi = {sizeof(mi)};
    mi.fMask = MIIM_ID | MIIM_STRING | MIIM_BITMAP;
    mi.wID = t_id;
    mi.dwTypeData = (WCHAR *)LABEL;
    mi.hbmpItem = LoadMenuIcon();
    if (InsertMenuItemW(menu, sep + 1, TRUE, &mi)) {
        InsertMenuW(menu, sep + 2, MF_BYPOSITION | MF_SEPARATOR, 0, NULL);
        RemoveMenu(menu, from + 2, MF_BYPOSITION);
    }
    return TRUE;
}

static LRESULT CALLBACK MenuHook(int code, WPARAM wp, LPARAM lp) {
    const CWPSTRUCT *msg = (const CWPSTRUCT *)lp;
    LRESULT r = CallNextHookEx(NULL, code, wp, lp);
    if (code == HC_ACTION && t_hook && msg->message == WM_INITMENUPOPUP && MoveItem((HMENU)msg->wParam)) StopWatching();
    return r;
}

static void WatchMenu(Ext *e, UINT id) {
    StopWatching();
    t_id = id;
    t_owner = e;
    t_hook = SetWindowsHookExW(WH_CALLWNDPROC, MenuHook, NULL, GetCurrentThreadId());
}

// ---- IUnknown ----
static HRESULT Query(Ext *e, REFIID iid, void **out) {
    if (IsEqualIID(iid, &IID_IUnknown) || IsEqualIID(iid, &IID_IShellExtInit)) *out = &e->init;
    else if (IsEqualIID(iid, &IID_IContextMenu)) *out = &e->menu;
    else { *out = NULL; return E_NOINTERFACE; }
    InterlockedIncrement(&e->refs);
    return S_OK;
}
static ULONG Release(Ext *e) {
    LONG n = InterlockedDecrement(&e->refs);
    if (!n) { if (t_owner == e) StopWatching(); CoTaskMemFree(e); InterlockedDecrement(&g_refs); }
    return n;
}
static HRESULT STDMETHODCALLTYPE InitQI(IShellExtInit *t, REFIID i, void **o) { return Query((Ext *)t, i, o); }
static ULONG STDMETHODCALLTYPE InitAddRef(IShellExtInit *t) { return InterlockedIncrement(&((Ext *)t)->refs); }
static ULONG STDMETHODCALLTYPE InitRelease(IShellExtInit *t) { return Release((Ext *)t); }
static HRESULT STDMETHODCALLTYPE MenuQI(IContextMenu *t, REFIID i, void **o) { return Query(FROM_MENU(t), i, o); }
static ULONG STDMETHODCALLTYPE MenuAddRef(IContextMenu *t) { return InterlockedIncrement(&FROM_MENU(t)->refs); }
static ULONG STDMETHODCALLTYPE MenuRelease(IContextMenu *t) { return Release(FROM_MENU(t)); }

// ---- IShellExtInit ----
static HRESULT STDMETHODCALLTYPE Initialize(IShellExtInit *t, PCIDLIST_ABSOLUTE pidl, IDataObject *data, HKEY key) {
    Ext *e = (Ext *)t;
    (void)data; (void)key;
    e->folder[0] = 0;
    // Pusty PIDL to pulpit. Foldery wirtualne ("Ten komputer") nie mają ścieżki.
    if (pidl && !ILIsEmpty(pidl) && !SHGetPathFromIDListEx(pidl, e->folder, ARRAYSIZE(e->folder), GPFIDL_DEFAULT))
        e->folder[0] = 0;
    return S_OK;
}

// ---- IContextMenu ----
static HRESULT STDMETHODCALLTYPE QueryContextMenu(IContextMenu *t, HMENU menu, UINT index, UINT first, UINT last, UINT flags) {
    Ext *e = FROM_MENU(t);
    if ((flags & CMF_DEFAULTONLY) || !e->folder[0] || first > last) return MAKE_HRESULT(SEVERITY_SUCCESS, 0, 0);
    MENUITEMINFOW mi = {sizeof(mi)};
    mi.fMask = MIIM_ID | MIIM_STRING | MIIM_BITMAP;
    mi.wID = first;
    mi.dwTypeData = (WCHAR *)LABEL;
    mi.hbmpItem = LoadMenuIcon();
    if (!InsertMenuItemW(menu, index, TRUE, &mi)) return HRESULT_FROM_WIN32(GetLastError());
    WatchMenu(e, first);
    return MAKE_HRESULT(SEVERITY_SUCCESS, 0, 1);
}

static HRESULT STDMETHODCALLTYPE InvokeCommand(IContextMenu *t, CMINVOKECOMMANDINFO *ci) {
    Ext *e = FROM_MENU(t);
    if (!IS_INTRESOURCE(ci->lpVerb) || LOWORD(ci->lpVerb) != 0) return E_FAIL;
    WCHAR program[MAX_PATH], args[2048];
    if (!ReadSetting(L"Program", program, MAX_PATH) || !ReadSetting(L"Arguments", args, 2048)) {
        MessageBoxW(ci->hwnd, L"Brak konfiguracji. Uruchom ponownie instalator PrawoKlik dla Claude Code.", LABEL, MB_ICONERROR);
        return S_OK;
    }
    // Folder idzie jako katalog roboczy, nie w argumentach: spacje, średniki i "C:\" niczego nie psują.
    SHELLEXECUTEINFOW se = {sizeof(se)};
    se.hwnd = ci->hwnd;
    se.lpFile = program;
    se.lpParameters = args;
    se.lpDirectory = e->folder;
    se.nShow = SW_SHOWNORMAL;
    ShellExecuteExW(&se); // przy błędzie system sam pokazuje komunikat
    return S_OK;
}

static HRESULT STDMETHODCALLTYPE GetCommandString(IContextMenu *t, UINT_PTR id, UINT type, UINT *r, CHAR *name, UINT max) {
    (void)t; (void)id; (void)type; (void)r; (void)name; (void)max;
    return E_NOTIMPL;
}

static IShellExtInitVtbl initVtbl = {InitQI, InitAddRef, InitRelease, Initialize};
static IContextMenuVtbl menuVtbl = {MenuQI, MenuAddRef, MenuRelease, QueryContextMenu, InvokeCommand, GetCommandString};

// ---- Fabryka klas ----
static HRESULT STDMETHODCALLTYPE FactoryQI(IClassFactory *t, REFIID iid, void **o) {
    if (IsEqualIID(iid, &IID_IUnknown) || IsEqualIID(iid, &IID_IClassFactory)) { *o = t; return S_OK; }
    *o = NULL;
    return E_NOINTERFACE;
}
static ULONG STDMETHODCALLTYPE FactoryRef(IClassFactory *t) { (void)t; return 1; }
static HRESULT STDMETHODCALLTYPE FactoryCreate(IClassFactory *t, IUnknown *outer, REFIID iid, void **o) {
    (void)t;
    *o = NULL;
    if (outer) return CLASS_E_NOAGGREGATION;
    Ext *e = CoTaskMemAlloc(sizeof(Ext));
    if (!e) return E_OUTOFMEMORY;
    ZeroMemory(e, sizeof(Ext));
    e->init.lpVtbl = &initVtbl;
    e->menu.lpVtbl = &menuVtbl;
    e->refs = 1;
    InterlockedIncrement(&g_refs);
    HRESULT hr = Query(e, iid, o);
    Release(e);
    return hr;
}
static HRESULT STDMETHODCALLTYPE FactoryLock(IClassFactory *t, BOOL lock) {
    (void)t;
    if (lock) InterlockedIncrement(&g_refs); else InterlockedDecrement(&g_refs);
    return S_OK;
}
static IClassFactoryVtbl factoryVtbl = {FactoryQI, FactoryRef, FactoryRef, FactoryCreate, FactoryLock};
static IClassFactory factory = {&factoryVtbl};

STDAPI DllGetClassObject(REFCLSID clsid, REFIID iid, void **o) {
    *o = NULL;
    return IsEqualCLSID(clsid, &CLSID_ClaudeMenu) ? FactoryQI(&factory, iid, o) : CLASS_E_CLASSNOTAVAILABLE;
}
STDAPI DllCanUnloadNow(void) { return g_refs ? S_FALSE : S_OK; }

BOOL WINAPI DllMain(HINSTANCE h, DWORD reason, void *reserved) {
    if (reason == DLL_PROCESS_ATTACH) DisableThreadLibraryCalls(h);
    if (reason == DLL_PROCESS_DETACH && !reserved && g_icon) DeleteObject(g_icon);
    return TRUE;
}
