/*
 * A stand-in for GameAssembly.so, the library an Il2Cpp game's code is compiled into. It offers
 * the three functions the bootstrap needs and counts how often the engine invokes a method.
 */
#include <stddef.h>

/* Il2Cpp's MethodInfo is opaque to callers; the name is all anyone asks this one for. */
typedef struct {
    const char *name;
} FakeMethod;

static int root_domain;
static int invocations;

void *il2cpp_init(const char *domain_name)
{
    (void)domain_name;
    return &root_domain;
}

void *il2cpp_runtime_invoke(const FakeMethod *method, void *target, void **arguments, void **exception)
{
    (void)method;
    (void)target;
    (void)arguments;
    if (exception != NULL)
        *exception = NULL;
    invocations++;
    return NULL;
}

const char *il2cpp_method_get_name(const FakeMethod *method)
{
    return method->name;
}

int fake_il2cpp_invocations(void)
{
    return invocations;
}
