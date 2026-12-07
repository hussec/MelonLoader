// macOS entry shim for Kiln.Bootstrap.dylib.
//
// dyld only honours interposing records that sit in the __DATA,__interpose section of an
// inserted image, and the NativeAOT compiler has no way to emit that section. This file supplies
// the two records and forwards them to the managed code it is linked with.

#include <dlfcn.h>
#include <libkern/OSCacheControl.h>
#include <pthread.h>
#include <string.h>
#include <sys/resource.h>

extern "C"
{
    // Implemented in Entry/MacEntry.cs.
    void kiln_macos_start();

    int KilnOnSetRlimit(int resource, rlimit* limit);
    void* KilnOnDlsym(void* handle, const char* symbol);

    void kiln_macos_register_dlsym(void* callback);
    void* kiln_macos_real_dlsym(void* handle, const char* symbol);
    int kiln_jit_copy(void* destination, const void* source, size_t length);
}

#define KILN_INTERPOSE(replacement, original) \
    __attribute__((used)) static struct { const void* with; const void* what; } kiln_interpose_##original \
    __attribute__((section("__DATA,__interpose"))) = { (const void*)(unsigned long)&replacement, (const void*)(unsigned long)&original };

// The Unity player raises its file-descriptor limit at the top of main, which makes setrlimit
// the earliest call that is certain to happen after dyld has finished and before any scripting
// runtime exists. The managed side copes with being called more than once.
int KilnOnSetRlimit(int resource, rlimit* limit)
{
    int result = setrlimit(resource, limit);
    kiln_macos_start();
    return result;
}

KILN_INTERPOSE(KilnOnSetRlimit, setrlimit)

// Called as (handle, symbol, address the system returned); the result replaces that address.
typedef void* (*SymbolCallback)(void* handle, const char* symbol, void* resolved);
static SymbolCallback s_callback = nullptr;

void kiln_macos_register_dlsym(void* callback)
{
    s_callback = (SymbolCallback)callback;
}

// Interposing never applies to the image that declares the record, so the dlsym referenced here
// is the system's. Managed code has to look symbols up through this function: a dlsym it bound
// by itself would be the interposed one, and the runtime detours would end up calling themselves.
void* kiln_macos_real_dlsym(void* handle, const char* symbol)
{
    return dlsym(handle, symbol);
}

// Copies into a MAP_JIT region on Apple silicon, where such pages are writable or executable for
// the calling thread but never both. Returns 1 when the copy was made. The managed core looks
// this export up by name and first calls it with a length of zero, which only asks whether the
// machine has that protection at all.
int kiln_jit_copy(void* destination, const void* source, size_t length)
{
#if defined(__arm64__)
    if (!pthread_jit_write_protect_supported_np())
        return 0;
    if (length == 0)
        return 1;
    if (destination == nullptr || source == nullptr)
        return 0;

    pthread_jit_write_protect_np(0);
    memcpy(destination, source, length);
    sys_icache_invalidate(destination, length);
    pthread_jit_write_protect_np(1);
    return 1;
#else
    (void)destination;
    (void)source;
    (void)length;
    return 0;
#endif
}

// UnityPlayer.dylib finds the scripting runtime's functions with dlsym. Its import table cannot
// be patched the way it is on Linux (chained fixups leave nothing for plthook to rewrite), so
// the lookup itself is interposed. Only mono_ and il2cpp_ names reach managed code: every other
// lookup in the process, including the ones AppKit makes while starting, passes straight through
// without entering the managed runtime.
void* KilnOnDlsym(void* handle, const char* symbol)
{
    void* resolved = dlsym(handle, symbol);

    if (s_callback == nullptr || symbol == nullptr)
        return resolved;

    if (strncmp(symbol, "mono_", 5) != 0 && strncmp(symbol, "il2cpp_", 7) != 0)
        return resolved;

    return s_callback(handle, symbol, resolved);
}

KILN_INTERPOSE(KilnOnDlsym, dlsym)
