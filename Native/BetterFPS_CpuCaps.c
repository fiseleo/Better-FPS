#include <stdint.h>
#include <cpuid.h>

/*
 * Compiled strictly with -O2 -mno-avx so CPUID/XGETBV capability probing
 * can never emit AVX/VEX instructions on older CPUs.
 *
 * Return bitmask:
 *   bit 0 (1): AVX  (hardware + OS XSAVE/YMM state enabled)
 *   bit 1 (2): AVX2 (requires AVX)
 *   bit 2 (4): FMA3 (requires AVX)
 *   bit 3 (8): BMI2
 */
__declspec(dllexport) uint32_t bfps_get_cpu_caps(void)
{
    uint32_t max_leaf = __get_cpuid_max(0, 0);
    if (max_leaf < 1u)
        return 0u;

    uint32_t eax = 0u, ebx = 0u, ecx = 0u, edx = 0u;
    __cpuid(1, eax, ebx, ecx, edx);

    int osxsave = (ecx & (1u << 27)) != 0u;
    int avx_bit = (ecx & (1u << 28)) != 0u;
    int fma_bit = (ecx & (1u << 12)) != 0u;

    int os_avx = 0;
    if (osxsave)
    {
        uint32_t xcr0_lo = 0u, xcr0_hi = 0u;
        __asm__ volatile(
            ".byte 0x0f, 0x01, 0xd0" /* xgetbv */
            : "=a"(xcr0_lo), "=d"(xcr0_hi)
            : "c"(0u)
        );
        (void)xcr0_hi;
        os_avx = ((xcr0_lo & 0x6u) == 0x6u);
    }

    int avx = avx_bit && os_avx;
    int avx2_bit = 0;
    int bmi2_bit = 0;

    if (max_leaf >= 7u)
    {
        uint32_t eax7 = 0u, ebx7 = 0u, ecx7 = 0u, edx7 = 0u;
        __cpuid_count(7, 0, eax7, ebx7, ecx7, edx7);
        (void)eax7; (void)ecx7; (void)edx7;
        avx2_bit = (ebx7 & (1u << 5)) != 0u;
        bmi2_bit = (ebx7 & (1u << 8)) != 0u;
    }

    uint32_t caps = 0u;
    if (avx)
        caps |= 1u;
    if (avx && avx2_bit)
        caps |= 2u;
    if (avx && fma_bit)
        caps |= 4u;
    if (bmi2_bit)
        caps |= 8u;

    return caps;
}
