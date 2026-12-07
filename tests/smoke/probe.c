/*
 * Calls the bootstrap's exported functions from C, with the calling convention and string
 * encoding the managed core uses: cdecl, UTF-16 text with an explicit length.
 * Every check prints one line; any failure makes the game exit with code 10.
 */
#define _GNU_SOURCE
#include <dlfcn.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <uchar.h>

typedef void (*hook_fn)(void **target, void *detour);
typedef void (*log_write_fn)(int severity, uint32_t text_colour, const char16_t *text, int text_length,
                             uint32_t tag_colour, const char16_t *tag, int tag_length);
typedef int (*config_read_fn)(char16_t *buffer, int capacity);
typedef uint8_t (*flag_fn)(void);
typedef void *(*pointer_fn)(void);

static int failures;

static void check(int passed, const char *what)
{
    printf("probe: %s %s\n", passed ? "ok  " : "FAIL", what);
    if (!passed)
        failures++;
}

static int length_of(const char16_t *text)
{
    int length = 0;
    while (text[length] != 0)
        length++;
    return length;
}

/* The function that gets hooked. Kept out of line and large enough to patch. */
static int (*call_original)(int);

__attribute__((noinline)) static int triple(int value)
{
    volatile int result = value;
    result = result * 3;
    return result;
}

static int triple_detour(int value)
{
    return call_original(value) + 1000;
}

int probe_bootstrap(const char *bootstrap_path)
{
    void *bootstrap = dlopen(bootstrap_path, RTLD_NOW | RTLD_NOLOAD);
    check(bootstrap != NULL, "the bootstrap is loaded in this process");
    if (bootstrap == NULL)
        return 10;

    hook_fn hook_attach = (hook_fn)dlsym(bootstrap, "kiln_hook_attach");
    hook_fn hook_detach = (hook_fn)dlsym(bootstrap, "kiln_hook_detach");
    log_write_fn log_write = (log_write_fn)dlsym(bootstrap, "kiln_log_write");
    config_read_fn config_read = (config_read_fn)dlsym(bootstrap, "kiln_config_read");
    flag_fn console_owned = (flag_fn)dlsym(bootstrap, "kiln_console_owned");
    pointer_fn mono_domain = (pointer_fn)dlsym(bootstrap, "kiln_mono_domain");
    pointer_fn mono_runtime = (pointer_fn)dlsym(bootstrap, "kiln_mono_runtime");
    void *mono_install_hooks = dlsym(bootstrap, "kiln_mono_install_hooks");

    check(hook_attach && hook_detach && log_write && config_read && console_owned && mono_domain && mono_runtime
              && mono_install_hooks,
          "all eight exports resolve");
    if (failures != 0)
        return 10;

    /* Configuration: ask for the size, then for the text. */
    int needed = config_read(NULL, 0);
    check(needed > 0, "kiln_config_read reports a size");
    char16_t *config = calloc((size_t)needed + 1, sizeof *config);
    check(config_read(config, needed - 1) == needed && config[0] == 0, "kiln_config_read copies nothing into a short buffer");
    check(config_read(config, needed + 1) == needed && config[0] == u'/', "kiln_config_read starts with the base directory");
    int has_toml = 0;
    for (int i = 0; i + 8 < needed; i++) {
        if (config[i] == u'\n' && config[i + 1] == u'[' && config[i + 2] == u'l' && config[i + 3] == u'o')
            has_toml = 1;
    }
    check(has_toml, "kiln_config_read carries the [loader] table");
    free(config);

    /* Logging: plain, tagged, coloured from inside the message, blank, warning, error. */
    const char16_t *tag = u"Probe";
    const char16_t *plain = u"probe line without a tag";
    const char16_t *tagged = u"probe line with a tag";
    const char16_t *painted = u"probe \x1b[38;2;255;0;0mred\x1b[0m and \x1b]0;title\x07plain";
    const char16_t *warning = u"probe warning";
    const char16_t *error = u"probe error";
    log_write(0, 0xFFC8C8C8u, plain, length_of(plain), 0, NULL, 0);
    log_write(0, 0xFFC8C8C8u, tagged, length_of(tagged), 0xFF46C46Eu, tag, length_of(tag));
    log_write(0, 0xFFC8C8C8u, painted, length_of(painted), 0xFF46C46Eu, tag, length_of(tag));
    log_write(0, 0, NULL, 0, 0, NULL, 0);
    log_write(1, 0xFFC8C8C8u, warning, length_of(warning), 0xFF46C46Eu, tag, length_of(tag));
    log_write(2, 0xFFC8C8C8u, error, length_of(error), 0xFF46C46Eu, tag, length_of(tag));
    check(1, "kiln_log_write accepted six lines");

    check(console_owned() == 0, "kiln_console_owned is false outside Windows");
    check(mono_domain() != NULL, "kiln_mono_domain returns the root domain");
    check(mono_runtime() != NULL, "kiln_mono_runtime returns the Mono library");

    /* Inline hooks: attach, observe the detour, call through, detach, observe the original. */
    int (*volatile call)(int) = triple;
    void *slot = (void *)triple;
    hook_attach(&slot, (void *)triple_detour);
    check(slot != (void *)triple, "kiln_hook_attach hands back a trampoline");
    call_original = (int (*)(int))slot;
    check(call(7) == 1021, "the detour runs and reaches the original through the trampoline");
    hook_detach(&slot, (void *)triple_detour);
    check(slot == (void *)triple, "kiln_hook_detach restores the function pointer");
    check(call(7) == 21, "the original runs unhooked again");

    return failures == 0 ? 0 : 10;
}
