#include <immintrin.h>
#include <math.h>
#include <stdint.h>
#include <string.h>

/* Signed integer division by 2^shift with truncation toward zero (matches C# int '/'). */
static inline __m256i div_pow2_trunc_epi32(__m256i x, int shift)
{
    __m256i sign = _mm256_srai_epi32(x, 31);
    __m256i bias = _mm256_srli_epi32(sign, 32 - shift);
    return _mm256_srai_epi32(_mm256_add_epi32(x, bias), shift);
}

/* 8-lane parallel xorshift32 PRNG. Caller must ensure all lanes are non-zero. */
static inline __m256i xorshift32_avx2(__m256i* state)
{
    __m256i x = *state;
    x = _mm256_xor_si256(x, _mm256_slli_epi32(x, 13));
    x = _mm256_xor_si256(x, _mm256_srli_epi32(x, 17));
    x = _mm256_xor_si256(x, _mm256_slli_epi32(x, 5));
    *state = x;
    return x;
}

static inline uint32_t xorshift32_scalar(uint32_t* state)
{
    uint32_t x = *state;
    x ^= x << 13;
    x ^= x >> 17;
    x ^= x << 5;
    *state = x;
    return x;
}

static inline __m256i make_rng_state(uint32_t seed, uint32_t lane_offset)
{
    uint32_t lanes[8];
    uint32_t base = seed ^ 0x9E3779B9u;
    for (int i = 0; i < 8; i++)
    {
        uint32_t s = base + (lane_offset + (uint32_t)i + 1u) * 0x7F4A7C15u;
        s ^= s >> 16;
        s *= 0x85EBCA6Bu;
        s ^= s >> 13;
        s *= 0xC2B2AE35u;
        s ^= s >> 16;
        lanes[i] = (s == 0u) ? (0xA5A5A5A5u ^ (lane_offset + (uint32_t)i)) : s;
    }
    return _mm256_loadu_si256((const __m256i*)lanes);
}

/* Safe aligned int32 gather of signed int16 elements: never reads past buffer end. */
static inline __m256i gather_i16_avx2(const int16_t* base, __m256i idx)
{
    __m256i word_idx = _mm256_srli_epi32(idx, 1);
    __m256i packed = _mm256_i32gather_epi32((const int*)base, word_idx, 4);
    __m256i is_odd = _mm256_and_si256(idx, _mm256_set1_epi32(1));
    __m256i shift_left = _mm256_slli_epi32(_mm256_sub_epi32(_mm256_set1_epi32(1), is_odd), 4);
    return _mm256_srai_epi32(_mm256_sllv_epi32(packed, shift_left), 16);
}

static inline float hsum_avx2(__m256 v)
{
    __m128 lo = _mm256_castps256_ps128(v);
    __m128 hi = _mm256_extractf128_ps(v, 1);
    __m128 sum = _mm_add_ps(lo, hi);
    __m128 shuf = _mm_movehdup_ps(sum);
    sum = _mm_add_ps(sum, shuf);
    shuf = _mm_movehl_ps(shuf, sum);
    sum = _mm_add_ss(sum, shuf);
    return _mm_cvtss_f32(sum);
}

/* Extracts m_PollutionTemp (upper int16 of each 32-bit NoisePollution cell) for one row into dst[1..size]. */
static inline void extract_noise_temp_row_avx2(const int32_t* row_src, int16_t* dst_padded, int32_t size)
{
    dst_padded[0] = 0;
    dst_padded[size + 1] = 0;
    for (int32_t x = 0; x < size; x += 16)
    {
        __m256i v0 = _mm256_loadu_si256((const __m256i*)(row_src + x));
        __m256i v1 = _mm256_loadu_si256((const __m256i*)(row_src + x + 8));
        __m256i t0 = _mm256_srai_epi32(v0, 16);
        __m256i t1 = _mm256_srai_epi32(v1, 16);
        __m256i packed = _mm256_packs_epi32(t0, t1);
        packed = _mm256_permute4x64_epi64(packed, 0xD8);
        _mm256_storeu_si256((__m256i*)(dst_padded + 1 + x), packed);
    }
}

/*
 * Kernel 1: Fused NoisePollutionSwapJob + NoisePollutionClearJob.
 * Layout: NoisePollution = { int16_t m_Pollution, int16_t m_PollutionTemp }.
 * Bit-exact with vanilla CS2 1.7 NoisePollutionSystem.
 */
__declspec(dllexport) int32_t bfps_noise_pollution_step_avx2(int16_t* map, int32_t size)
{
    if (!map || size < 16 || size > 1024 || (size & 15) != 0)
        return 0;

    int32_t* cells = (int32_t*)map;
    int16_t row_buf[3][1026];
    const __m256i mask_low16 = _mm256_set1_epi32(0x0000FFFF);

    memset(row_buf[0], 0, (size_t)(size + 2) * sizeof(int16_t));
    extract_noise_temp_row_avx2(cells, row_buf[1], size);

    for (int32_t y = 0; y < size; y++)
    {
        const int16_t* prev = row_buf[y % 3];
        const int16_t* curr = row_buf[(y + 1) % 3];
        int16_t* next = row_buf[(y + 2) % 3];

        if (y + 1 < size)
            extract_noise_temp_row_avx2(cells + (y + 1) * size, next, size);
        else
            memset(next, 0, (size_t)(size + 2) * sizeof(int16_t));

        int32_t* out_row = cells + y * size;
        for (int32_t x = 0; x < size; x += 16)
        {
            /* Low 8 cells */
            __m256i c0 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x + 1)));
            __m256i l0 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x)));
            __m256i r0 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x + 2)));
            __m256i u0 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(prev + x + 1)));
            __m256i d0 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(next + x + 1)));
            __m256i ul0 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(prev + x)));
            __m256i ur0 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(prev + x + 2)));
            __m256i dl0 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(next + x)));
            __m256i dr0 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(next + x + 2)));

            __m256i card0 = _mm256_add_epi32(_mm256_add_epi32(l0, r0), _mm256_add_epi32(u0, d0));
            __m256i diag0 = _mm256_add_epi32(_mm256_add_epi32(ul0, ur0), _mm256_add_epi32(dl0, dr0));
            __m256i res0 = _mm256_add_epi32(
                _mm256_add_epi32(div_pow2_trunc_epi32(c0, 2), div_pow2_trunc_epi32(card0, 3)),
                div_pow2_trunc_epi32(diag0, 4));
            _mm256_storeu_si256((__m256i*)(out_row + x), _mm256_and_si256(res0, mask_low16));

            /* High 8 cells */
            __m256i c1 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x + 9)));
            __m256i l1 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x + 8)));
            __m256i r1 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x + 10)));
            __m256i u1 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(prev + x + 9)));
            __m256i d1 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(next + x + 9)));
            __m256i ul1 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(prev + x + 8)));
            __m256i ur1 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(prev + x + 10)));
            __m256i dl1 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(next + x + 8)));
            __m256i dr1 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(next + x + 10)));

            __m256i card1 = _mm256_add_epi32(_mm256_add_epi32(l1, r1), _mm256_add_epi32(u1, d1));
            __m256i diag1 = _mm256_add_epi32(_mm256_add_epi32(ul1, ur1), _mm256_add_epi32(dl1, dr1));
            __m256i res1 = _mm256_add_epi32(
                _mm256_add_epi32(div_pow2_trunc_epi32(c1, 2), div_pow2_trunc_epi32(card1, 3)),
                div_pow2_trunc_epi32(diag1, 4));
            _mm256_storeu_si256((__m256i*)(out_row + x + 8), _mm256_and_si256(res1, mask_low16));
        }
    }

    return size * size;
}

/*
 * Kernel 2: Vectorized GroundPollutionSystem.PollutionFadeJob.
 * Layout: GroundPollution = { int16_t m_Pollution }.
 */
__declspec(dllexport) int32_t bfps_ground_pollution_fade_avx2(
    int16_t* map,
    int32_t count,
    float fade_amount,
    uint32_t seed)
{
    if (!map || count <= 0)
        return 0;

    if (fade_amount < 0.0f)
        fade_amount = 0.0f;
    if (fade_amount > 32767.0f)
        fade_amount = 32767.0f;

    int32_t base_dec = (int32_t)floorf(fade_amount);
    double frac = (double)fade_amount - (double)base_dec;
    if (frac < 0.0) frac = 0.0;
    if (frac > 1.0) frac = 1.0;
    uint32_t threshold = (frac >= 1.0) ? 0xFFFFFFFFu : (uint32_t)(frac * 4294967296.0);

    const __m256i v_base_dec = _mm256_set1_epi32(base_dec);
    const __m256i v_sign_flip = _mm256_set1_epi32((int32_t)0x80000000u);
    const __m256i v_thresh_flip = _mm256_xor_si256(_mm256_set1_epi32((int32_t)threshold), v_sign_flip);
    const __m256i v_zero = _mm256_setzero_si256();
    const int has_frac = (frac > 0.0);

    __m256i rng0 = make_rng_state(seed, 0u);
    __m256i rng1 = make_rng_state(seed, 8u);

    int32_t i = 0;
    for (; i + 16 <= count; i += 16)
    {
        __m256i dec0 = v_base_dec;
        __m256i dec1 = v_base_dec;
        if (has_frac)
        {
            __m256i r0 = _mm256_xor_si256(xorshift32_avx2(&rng0), v_sign_flip);
            __m256i r1 = _mm256_xor_si256(xorshift32_avx2(&rng1), v_sign_flip);
            /* cmpgt returns -1 when threshold > r (unsigned r < threshold). Subtracting -1 adds 1. */
            __m256i m0 = _mm256_cmpgt_epi32(v_thresh_flip, r0);
            __m256i m1 = _mm256_cmpgt_epi32(v_thresh_flip, r1);
            dec0 = _mm256_sub_epi32(dec0, m0);
            dec1 = _mm256_sub_epi32(dec1, m1);
        }

        __m256i dec16 = _mm256_packs_epi32(dec0, dec1);
        dec16 = _mm256_permute4x64_epi64(dec16, 0xD8);

        __m256i v = _mm256_loadu_si256((const __m256i*)(map + i));
        __m256i pos_mask = _mm256_cmpgt_epi16(v, v_zero);
        __m256i dec_applied = _mm256_and_si256(dec16, pos_mask);
        __m256i sub = _mm256_sub_epi16(v, dec_applied);
        __m256i clamped = _mm256_max_epi16(sub, v_zero);
        __m256i out = _mm256_blendv_epi8(v, clamped, pos_mask);
        _mm256_storeu_si256((__m256i*)(map + i), out);
    }

    uint32_t s_rng = seed ^ 0xA341316Cu;
    if (s_rng == 0u) s_rng = 0x13579BDFu;
    for (; i < count; i++)
    {
        int16_t v = map[i];
        if (v > 0)
        {
            int32_t dec = base_dec;
            if (has_frac && xorshift32_scalar(&s_rng) < threshold)
                dec++;
            int32_t next_v = (int32_t)v - dec;
            map[i] = (int16_t)(next_v < 0 ? 0 : next_v);
        }
    }

    return count;
}

/*
 * Kernel 3: AirPollutionSystem.AirPollutionMoveJob (AVX2 + FMA3 + vpgather).
 * Pass 1: Wind advection with bilinear gather sampling into scratch_buf.
 * Pass 2: 5-point diffusion + vectorized stochastic fade + clamp [0, 32767].
 */
__declspec(dllexport) int32_t bfps_air_pollution_step_avx2(
    int16_t* pollution_map,
    const float* wind_map,
    int32_t poll_size,
    int32_t wind_size,
    float map_size,
    float advection_speed,
    float fade_amount,
    uint32_t seed,
    int16_t* scratch_buf)
{
    if (!pollution_map || !wind_map || !scratch_buf)
        return 0;
    if (poll_size < 16 || poll_size > 1024 || (poll_size & 15) != 0)
        return 0;
    if (wind_size < 4 || wind_size > 1024 || map_size <= 0.0f)
        return 0;

    const float cell_size = map_size / (float)poll_size;
    const float inv_map = 1.0f / map_size;
    const float half_map = -0.5f * map_size;

    const __m256 v_cell_size = _mm256_set1_ps(cell_size);
    const __m256 v_inv_map = _mm256_set1_ps(inv_map);
    const __m256 v_half_map = _mm256_set1_ps(half_map);
    const __m256 v_half = _mm256_set1_ps(0.5f);
    const __m256 v_wind_size_f = _mm256_set1_ps((float)wind_size);
    const __m256 v_poll_size_f = _mm256_set1_ps((float)poll_size);
    const __m256 v_adv_speed = _mm256_set1_ps(advection_speed);
    const __m256 v_lanes = _mm256_setr_ps(0.5f, 1.5f, 2.5f, 3.5f, 4.5f, 5.5f, 6.5f, 7.5f);

    const __m256i v_zero_i = _mm256_setzero_si256();
    const __m256i v_one_i = _mm256_set1_epi32(1);
    const __m256i v_wind_max = _mm256_set1_epi32(wind_size - 1);
    const __m256i v_poll_size_i = _mm256_set1_epi32(poll_size);
    const __m256i v_poll_max = _mm256_set1_epi32(poll_size - 2);

    /* Pass 1: Wind advection + bilinear gather sampling -> scratch_buf */
    for (int32_t y = 0; y < poll_size; y++)
    {
        float z_pos_scalar = half_map + ((float)y + 0.5f) * cell_size;
        __m256 z_pos = _mm256_set1_ps(z_pos_scalar);
        int32_t row_off = y * poll_size;

        /* Precompute wind Z terms for entire row */
        float wz_s = (0.5f + z_pos_scalar * inv_map) * (float)wind_size;
        int32_t wcz_s = (int32_t)floorf(wz_s);
        if (wcz_s < 0) wcz_s = 0;
        if (wcz_s > wind_size - 1) wcz_s = wind_size - 1;
        int32_t wnz_s = (wcz_s + 1 < wind_size) ? (wcz_s + 1) : (wind_size - 1);
        float wfz_s = wz_s - (float)wcz_s;

        __m256i wcz_row = _mm256_set1_epi32(wcz_s * wind_size);
        __m256i wnz_row = _mm256_set1_epi32(wnz_s * wind_size);
        __m256 wfz = _mm256_set1_ps(wfz_s);

        for (int32_t x = 0; x < poll_size; x += 8)
        {
            __m256 x_plus_half = _mm256_add_ps(_mm256_set1_ps((float)x), v_lanes);
            __m256 x_pos = _mm256_fmadd_ps(x_plus_half, v_cell_size, v_half_map);

            /* Wind coordinates & clamped corners */
            __m256 wx = _mm256_mul_ps(_mm256_fmadd_ps(x_pos, v_inv_map, v_half), v_wind_size_f);
            __m256 wcx_f = _mm256_floor_ps(wx);
            __m256i wcx = _mm256_cvttps_epi32(wcx_f);
            wcx = _mm256_min_epi32(_mm256_max_epi32(wcx, v_zero_i), v_wind_max);
            __m256i wnx = _mm256_min_epi32(_mm256_add_epi32(wcx, v_one_i), v_wind_max);
            __m256 wfx = _mm256_sub_ps(wx, _mm256_cvtepi32_ps(wcx));

            __m256i wi00 = _mm256_slli_epi32(_mm256_add_epi32(wcx, wcz_row), 1);
            __m256i wi10 = _mm256_slli_epi32(_mm256_add_epi32(wnx, wcz_row), 1);
            __m256i wi01 = _mm256_slli_epi32(_mm256_add_epi32(wcx, wnz_row), 1);
            __m256i wi11 = _mm256_slli_epi32(_mm256_add_epi32(wnx, wnz_row), 1);

            /* Gather wind.x */
            __m256 wx00 = _mm256_i32gather_ps(wind_map, wi00, 4);
            __m256 wx10 = _mm256_i32gather_ps(wind_map, wi10, 4);
            __m256 wx01 = _mm256_i32gather_ps(wind_map, wi01, 4);
            __m256 wx11 = _mm256_i32gather_ps(wind_map, wi11, 4);
            __m256 wxt = _mm256_fmadd_ps(wfx, _mm256_sub_ps(wx10, wx00), wx00);
            __m256 wxb = _mm256_fmadd_ps(wfx, _mm256_sub_ps(wx11, wx01), wx01);
            __m256 wind_x = _mm256_fmadd_ps(wfz, _mm256_sub_ps(wxb, wxt), wxt);

            /* Gather wind.y */
            __m256 wy00 = _mm256_i32gather_ps(wind_map + 1, wi00, 4);
            __m256 wy10 = _mm256_i32gather_ps(wind_map + 1, wi10, 4);
            __m256 wy01 = _mm256_i32gather_ps(wind_map + 1, wi01, 4);
            __m256 wy11 = _mm256_i32gather_ps(wind_map + 1, wi11, 4);
            __m256 wyt = _mm256_fmadd_ps(wfx, _mm256_sub_ps(wy10, wy00), wy00);
            __m256 wyb = _mm256_fmadd_ps(wfx, _mm256_sub_ps(wy11, wy01), wy01);
            __m256 wind_y = _mm256_fmadd_ps(wfz, _mm256_sub_ps(wyb, wyt), wyt);

            /* Advected position: pos - advection_speed * wind */
            __m256 adv_x = _mm256_fnmadd_ps(v_adv_speed, wind_x, x_pos);
            __m256 adv_z = _mm256_fnmadd_ps(v_adv_speed, wind_y, z_pos);

            /* Pollution coords: GetCellCoords(advPos) - 0.5f */
            __m256 px = _mm256_fmsub_ps(_mm256_fmadd_ps(adv_x, v_inv_map, v_half), v_poll_size_f, v_half);
            __m256 pz = _mm256_fmsub_ps(_mm256_fmadd_ps(adv_z, v_inv_map, v_half), v_poll_size_f, v_half);

            __m256i pcx = _mm256_cvttps_epi32(_mm256_floor_ps(px));
            __m256i pcz = _mm256_cvttps_epi32(_mm256_floor_ps(pz));
            pcx = _mm256_min_epi32(_mm256_max_epi32(pcx, v_zero_i), v_poll_max);
            pcz = _mm256_min_epi32(_mm256_max_epi32(pcz, v_zero_i), v_poll_max);

            __m256 pfx = _mm256_sub_ps(px, _mm256_cvtepi32_ps(pcx));
            __m256 pfz = _mm256_sub_ps(pz, _mm256_cvtepi32_ps(pcz));

            __m256i pi00 = _mm256_add_epi32(pcx, _mm256_mullo_epi32(pcz, v_poll_size_i));
            __m256i pi10 = _mm256_add_epi32(pi00, v_one_i);
            __m256i pi01 = _mm256_add_epi32(pi00, v_poll_size_i);
            __m256i pi11 = _mm256_add_epi32(pi01, v_one_i);

            __m256 p00 = _mm256_cvtepi32_ps(gather_i16_avx2(pollution_map, pi00));
            __m256 p10 = _mm256_cvtepi32_ps(gather_i16_avx2(pollution_map, pi10));
            __m256 p01 = _mm256_cvtepi32_ps(gather_i16_avx2(pollution_map, pi01));
            __m256 p11 = _mm256_cvtepi32_ps(gather_i16_avx2(pollution_map, pi11));

            __m256 pt = _mm256_fmadd_ps(pfx, _mm256_sub_ps(p10, p00), p00);
            __m256 pb = _mm256_fmadd_ps(pfx, _mm256_sub_ps(p11, p01), p01);
            __m256 pres = _mm256_fmadd_ps(pfz, _mm256_sub_ps(pb, pt), pt);

            __m256 pround = _mm256_round_ps(pres, _MM_FROUND_TO_NEAREST_INT | _MM_FROUND_NO_EXC);
            __m256i pi32 = _mm256_cvtps_epi32(pround);
            __m128i p16 = _mm_packs_epi32(
                _mm256_castsi256_si128(pi32),
                _mm256_extracti128_si256(pi32, 1));
            _mm_storeu_si128((__m128i*)(scratch_buf + row_off + x), p16);
        }
    }

    /* Pass 2: 5-point diffusion + stochastic fade + clamp [0, 32767] -> pollution_map */
    if (fade_amount < 0.0f) fade_amount = 0.0f;
    if (fade_amount > 32767.0f) fade_amount = 32767.0f;
    int32_t base_fade = (int32_t)floorf(fade_amount);
    double frac = (double)fade_amount - (double)base_fade;
    if (frac < 0.0) frac = 0.0;
    if (frac > 1.0) frac = 1.0;
    uint32_t threshold = (frac >= 1.0) ? 0xFFFFFFFFu : (uint32_t)(frac * 4294967296.0);
    const int has_frac = (frac > 0.0);

    const __m256i v_base_fade = _mm256_set1_epi32(base_fade);
    const __m256i v_sign_flip = _mm256_set1_epi32((int32_t)0x80000000u);
    const __m256i v_thresh_flip = _mm256_xor_si256(_mm256_set1_epi32((int32_t)threshold), v_sign_flip);
    const __m256i v_max_poll = _mm256_set1_epi32(32767);

    __m256i rng0 = make_rng_state(seed, 16u);
    __m256i rng1 = make_rng_state(seed, 24u);

    int16_t row_buf[3][1026];
    memset(row_buf[0], 0, (size_t)(poll_size + 2) * sizeof(int16_t));
    row_buf[1][0] = 0;
    row_buf[1][poll_size + 1] = 0;
    memcpy(row_buf[1] + 1, scratch_buf, (size_t)poll_size * sizeof(int16_t));

    for (int32_t y = 0; y < poll_size; y++)
    {
        const int16_t* prev = row_buf[y % 3];
        const int16_t* curr = row_buf[(y + 1) % 3];
        int16_t* next = row_buf[(y + 2) % 3];

        if (y + 1 < poll_size)
        {
            next[0] = 0;
            next[poll_size + 1] = 0;
            memcpy(next + 1, scratch_buf + (y + 1) * poll_size, (size_t)poll_size * sizeof(int16_t));
        }
        else
        {
            memset(next, 0, (size_t)(poll_size + 2) * sizeof(int16_t));
        }

        int16_t* dst = pollution_map + y * poll_size;
        for (int32_t x = 0; x < poll_size; x += 16)
        {
            __m256i f0 = v_base_fade;
            __m256i f1 = v_base_fade;
            if (has_frac)
            {
                __m256i r0 = _mm256_xor_si256(xorshift32_avx2(&rng0), v_sign_flip);
                __m256i r1 = _mm256_xor_si256(xorshift32_avx2(&rng1), v_sign_flip);
                f0 = _mm256_sub_epi32(f0, _mm256_cmpgt_epi32(v_thresh_flip, r0));
                f1 = _mm256_sub_epi32(f1, _mm256_cmpgt_epi32(v_thresh_flip, r1));
            }

            /* Low 8 cells */
            __m256i c0 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x + 1)));
            __m256i l0 = _mm256_srai_epi32(_mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x))), 3);
            __m256i r0 = _mm256_srai_epi32(_mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x + 2))), 3);
            __m256i u0 = _mm256_srai_epi32(_mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(prev + x + 1))), 3);
            __m256i d0 = _mm256_srai_epi32(_mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(next + x + 1))), 3);
            __m256i sub0 = _mm256_add_epi32(_mm256_srai_epi32(c0, 1), f0);
            __m256i p0 = _mm256_add_epi32(c0, _mm256_add_epi32(_mm256_add_epi32(l0, r0), _mm256_add_epi32(u0, d0)));
            p0 = _mm256_sub_epi32(p0, sub0);
            p0 = _mm256_min_epi32(_mm256_max_epi32(p0, v_zero_i), v_max_poll);

            /* High 8 cells */
            __m256i c1 = _mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x + 9)));
            __m256i l1 = _mm256_srai_epi32(_mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x + 8))), 3);
            __m256i r1 = _mm256_srai_epi32(_mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(curr + x + 10))), 3);
            __m256i u1 = _mm256_srai_epi32(_mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(prev + x + 9))), 3);
            __m256i d1 = _mm256_srai_epi32(_mm256_cvtepi16_epi32(_mm_loadu_si128((const __m128i*)(next + x + 9))), 3);
            __m256i sub1 = _mm256_add_epi32(_mm256_srai_epi32(c1, 1), f1);
            __m256i p1 = _mm256_add_epi32(c1, _mm256_add_epi32(_mm256_add_epi32(l1, r1), _mm256_add_epi32(u1, d1)));
            p1 = _mm256_sub_epi32(p1, sub1);
            p1 = _mm256_min_epi32(_mm256_max_epi32(p1, v_zero_i), v_max_poll);

            __m256i packed = _mm256_packs_epi32(p0, p1);
            packed = _mm256_permute4x64_epi64(packed, 0xD8);
            _mm256_storeu_si256((__m256i*)(dst + x), packed);
        }
    }

    return poll_size * poll_size;
}

/*
 * Kernel 4: WindSimulationSystem.UpdatePressureJob over Z-slice range [z_start, z_end).
 * Layout: WindCell = { float m_Pressure, float vx, float vy, float vz }.
 * Thread-safe across disjoint Z-slices (reads only velocities from z-1, writes only pressure in z).
 */
__declspec(dllexport) int32_t bfps_wind_pressure_slice_avx2(
    float* cells,
    int32_t res_x,
    int32_t res_y,
    int32_t res_z,
    int32_t z_start,
    int32_t z_end,
    float wind_x,
    float wind_y)
{
    if (!cells || res_x < 2 || res_y < 2 || res_z < 2)
        return 0;
    if (z_start < 0) z_start = 0;
    if (z_end > res_z) z_end = res_z;
    if (z_start >= z_end)
        return 0;

    const int32_t stride_z = res_x * res_y;
    const float wind_len = sqrtf(wind_x * wind_x + wind_y * wind_y);
    const int has_wind = (wind_len > 1e-6f);
    const float nwx = has_wind ? (wind_x / wind_len) : 0.0f;
    const float nwy = has_wind ? (wind_y / wind_len) : 0.0f;
    const float half_x = (float)(res_x / 2);
    const float half_y = (float)(res_y / 2);

    const __m256i v_stride_cell = _mm256_setr_epi32(0, 4, 8, 12, 16, 20, 24, 28);
    const __m256 v_lanes_i = _mm256_setr_ps(0.0f, 1.0f, 2.0f, 3.0f, 4.0f, 5.0f, 6.0f, 7.0f);
    const __m256 v_half_x = _mm256_set1_ps(half_x);
    const __m256 v_nwx = _mm256_set1_ps(nwx);
    const __m256 v_nwy = _mm256_set1_ps(nwy);
    const __m256 v_01 = _mm256_set1_ps(0.1f);
    const __m256 v_2 = _mm256_set1_ps(2.0f);
    const __m256 v_1 = _mm256_set1_ps(1.0f);
    const __m256 v_40 = _mm256_set1_ps(40.0f);
    const __m256 v_neg20 = _mm256_set1_ps(-20.0f);

    int32_t processed = 0;

    for (int32_t z = z_start; z < z_end; z++)
    {
        float* slice = cells + (size_t)z * (size_t)stride_z * 4u;

        /* Part A: Interior divergence pressure update */
        if (z < res_z - 1)
        {
            for (int32_t y = 0; y < res_y - 1; y++)
            {
                float* row = slice + (size_t)y * (size_t)res_x * 4u;
                float* prev_y_row = slice + (size_t)(y - 1) * (size_t)res_x * 4u;
                float* prev_z_row = (cells + (size_t)(z - 1) * (size_t)stride_z * 4u) + (size_t)y * (size_t)res_x * 4u;

                /* x = 0 scalar (no x-1 neighbor) */
                {
                    float p = row[0] - (row[1] + row[2] + row[3]);
                    if (y > 0) p += prev_y_row[2];
                    if (z > 0) p += prev_z_row[3];
                    row[0] = p;
                }

                /* x = 1..res_x-2 vectorized 8 cells at a time */
                int32_t x = 1;
                for (; x + 8 <= res_x - 1; x += 8)
                {
                    float* cur = row + (size_t)x * 4u;
                    __m256 p  = _mm256_i32gather_ps(cur + 0, v_stride_cell, 4);
                    __m256 vx = _mm256_i32gather_ps(cur + 1, v_stride_cell, 4);
                    __m256 vy = _mm256_i32gather_ps(cur + 2, v_stride_cell, 4);
                    __m256 vz = _mm256_i32gather_ps(cur + 3, v_stride_cell, 4);
                    __m256 pvx = _mm256_i32gather_ps(cur - 4 + 1, v_stride_cell, 4);

                    __m256 div = _mm256_add_ps(_mm256_add_ps(vx, vy), vz);
                    __m256 p_new = _mm256_add_ps(_mm256_sub_ps(p, div), pvx);

                    if (y > 0)
                    {
                        __m256 pvy = _mm256_i32gather_ps(prev_y_row + (size_t)x * 4u + 2, v_stride_cell, 4);
                        p_new = _mm256_add_ps(p_new, pvy);
                    }
                    if (z > 0)
                    {
                        __m256 pvz = _mm256_i32gather_ps(prev_z_row + (size_t)x * 4u + 3, v_stride_cell, 4);
                        p_new = _mm256_add_ps(p_new, pvz);
                    }

                    float out_p[8];
                    _mm256_storeu_ps(out_p, p_new);
                    cur[0]  = out_p[0]; cur[4]  = out_p[1];
                    cur[8]  = out_p[2]; cur[12] = out_p[3];
                    cur[16] = out_p[4]; cur[20] = out_p[5];
                    cur[24] = out_p[6]; cur[28] = out_p[7];
                }

                for (; x < res_x - 1; x++)
                {
                    float* cur = row + (size_t)x * 4u;
                    float p = cur[0] - (cur[1] + cur[2] + cur[3]) + cur[-4 + 1];
                    if (y > 0) p += prev_y_row[(size_t)x * 4u + 2];
                    if (z > 0) p += prev_z_row[(size_t)x * 4u + 3];
                    cur[0] = p;
                }
            }
        }

        /* Part B: Perimeter boundary pressure relaxation */
        if (has_wind)
        {
            float z_pow = powf((1.0f + (float)z) / (1.0f + (float)res_z), 1.0f / 7.0f);
            __m256 v_wind_z = _mm256_set1_ps(wind_len * z_pow);

            /* Top row (y = 0) and bottom row (y = res_y - 1) */
            int32_t border_ys[2] = { 0, res_y - 1 };
            for (int bi = 0; bi < 2; bi++)
            {
                int32_t by = border_ys[bi];
                float* row = slice + (size_t)by * (size_t)res_x * 4u;
                float dy_s = (float)by - half_y;
                __m256 dy = _mm256_set1_ps(dy_s);
                __m256 dy_nwy = _mm256_mul_ps(dy, v_nwy);
                __m256 dy_sq = _mm256_mul_ps(dy, dy);

                int32_t x = 0;
                for (; x + 8 <= res_x; x += 8)
                {
                    float* cur = row + (size_t)x * 4u;
                    __m256 dx = _mm256_sub_ps(_mm256_add_ps(_mm256_set1_ps((float)x), v_lanes_i), v_half_x);
                    __m256 len_sq = _mm256_fmadd_ps(dx, dx, dy_sq);
                    __m256 inv_len = _mm256_div_ps(v_1, _mm256_sqrt_ps(len_sq));
                    __m256 num = _mm256_mul_ps(_mm256_fmadd_ps(dx, v_nwx, dy_nwy), inv_len);
                    __m256 num3 = _mm256_mul_ps(v_01, _mm256_sub_ps(v_2, num));
                    __m256 num4 = _mm256_mul_ps(_mm256_fmadd_ps(v_neg20, _mm256_add_ps(v_1, num), v_40), v_wind_z);

                    __m256 p = _mm256_i32gather_ps(cur, v_stride_cell, 4);
                    __m256 gt_mask = _mm256_cmp_ps(num4, p, _CMP_GT_OQ);
                    __m256 p_up = _mm256_min_ps(num4, _mm256_add_ps(p, num3));
                    __m256 p_dn = _mm256_max_ps(num4, _mm256_sub_ps(p, num3));
                    __m256 p_new = _mm256_blendv_ps(p_dn, p_up, gt_mask);

                    float out_p[8];
                    _mm256_storeu_ps(out_p, p_new);
                    cur[0]  = out_p[0]; cur[4]  = out_p[1];
                    cur[8]  = out_p[2]; cur[12] = out_p[3];
                    cur[16] = out_p[4]; cur[20] = out_p[5];
                    cur[24] = out_p[6]; cur[28] = out_p[7];
                }

                for (; x < res_x; x++)
                {
                    float dx_s = (float)x - half_x;
                    float len = sqrtf(dx_s * dx_s + dy_s * dy_s);
                    float num = (len > 1e-6f) ? ((dx_s * nwx + dy_s * nwy) / len) : 0.0f;
                    float num3 = 0.1f * (2.0f - num);
                    float num4 = (40.0f - 20.0f * (1.0f + num)) * wind_len * z_pow;
                    float* cur = row + (size_t)x * 4u;
                    float p = cur[0];
                    cur[0] = (num4 > p) ? fminf(num4, p + num3) : fmaxf(num4, p - num3);
                }
            }

            /* Left column (x = 0) and right column (x = res_x - 1) for y = 1..res_y-2 */
            int32_t border_xs[2] = { 0, res_x - 1 };
            for (int32_t y = 1; y < res_y - 1; y++)
            {
                float dy_s = (float)y - half_y;
                float* row = slice + (size_t)y * (size_t)res_x * 4u;
                for (int bi = 0; bi < 2; bi++)
                {
                    int32_t bx = border_xs[bi];
                    float dx_s = (float)bx - half_x;
                    float len = sqrtf(dx_s * dx_s + dy_s * dy_s);
                    float num = (len > 1e-6f) ? ((dx_s * nwx + dy_s * nwy) / len) : 0.0f;
                    float num3 = 0.1f * (2.0f - num);
                    float num4 = (40.0f - 20.0f * (1.0f + num)) * wind_len * z_pow;
                    float* cur = row + (size_t)bx * 4u;
                    float p = cur[0];
                    cur[0] = (num4 > p) ? fminf(num4, p + num3) : fmaxf(num4, p - num3);
                }
            }
        }

        processed += stride_z;
    }

    return processed;
}

/*
 * Kernel 5: TrafficAmbienceSystem.TrafficAmbienceUpdateJob.
 * Layout: TrafficAmbienceCell = { float m_Accumulator, float m_Traffic }.
 * Bit-exact: m_Traffic = m_Accumulator; m_Accumulator = 0f.
 */
__declspec(dllexport) int32_t bfps_traffic_ambience_swap_avx2(float* cells, int32_t count)
{
    if (!cells || count <= 0)
        return 0;

    const __m256 v_zero = _mm256_setzero_ps();
    int32_t i = 0;
    for (; i + 4 <= count; i += 4)
    {
        float* ptr = cells + (size_t)i * 2u;
        __m256 v = _mm256_loadu_ps(ptr);
        /* 0xA0 = [0, 0, 2, 2] per 128-bit lane -> [a0, a0, a1, a1, a2, a2, a3, a3] */
        __m256 shifted = _mm256_permute_ps(v, 0xA0);
        /* 0xAA = select odd floats from shifted, even floats from zero -> [0, a0, 0, a1, 0, a2, 0, a3] */
        __m256 out = _mm256_blend_ps(v_zero, shifted, 0xAA);
        _mm256_storeu_ps(ptr, out);
    }

    for (; i < count; i++)
    {
        float* ptr = cells + (size_t)i * 2u;
        ptr[1] = ptr[0];
        ptr[0] = 0.0f;
    }

    return count;
}

/*
 * Kernel 6: AVX2 frame-stats reduction for FrameStatsRingBuffer.
 * Writes 5 sums into out_sums[0..4] = { cpuMain, cpuGame, cpuRender, gpu, delta }
 * and count of (gpu > cpuMain) into *out_gpu_bound.
 */
__declspec(dllexport) int32_t bfps_frame_stats_avx2(
    const float* cpu_main,
    const float* cpu_game,
    const float* cpu_render,
    const float* gpu,
    const float* delta,
    int32_t count,
    float* out_sums,
    int32_t* out_gpu_bound)
{
    if (!cpu_main || !cpu_game || !cpu_render || !gpu || !delta || !out_sums || !out_gpu_bound || count <= 0)
        return 0;

    __m256 acc_main = _mm256_setzero_ps();
    __m256 acc_game = _mm256_setzero_ps();
    __m256 acc_render = _mm256_setzero_ps();
    __m256 acc_gpu = _mm256_setzero_ps();
    __m256 acc_delta = _mm256_setzero_ps();
    int32_t gpu_bound = 0;

    int32_t i = 0;
    for (; i + 8 <= count; i += 8)
    {
        __m256 v_main = _mm256_loadu_ps(cpu_main + i);
        __m256 v_game = _mm256_loadu_ps(cpu_game + i);
        __m256 v_render = _mm256_loadu_ps(cpu_render + i);
        __m256 v_gpu = _mm256_loadu_ps(gpu + i);
        __m256 v_delta = _mm256_loadu_ps(delta + i);

        acc_main = _mm256_add_ps(acc_main, v_main);
        acc_game = _mm256_add_ps(acc_game, v_game);
        acc_render = _mm256_add_ps(acc_render, v_render);
        acc_gpu = _mm256_add_ps(acc_gpu, v_gpu);
        acc_delta = _mm256_add_ps(acc_delta, v_delta);

        __m256 gt = _mm256_cmp_ps(v_gpu, v_main, _CMP_GT_OQ);
        gpu_bound += __builtin_popcount((unsigned int)_mm256_movemask_ps(gt));
    }

    float s_main = hsum_avx2(acc_main);
    float s_game = hsum_avx2(acc_game);
    float s_render = hsum_avx2(acc_render);
    float s_gpu = hsum_avx2(acc_gpu);
    float s_delta = hsum_avx2(acc_delta);

    for (; i < count; i++)
    {
        s_main += cpu_main[i];
        s_game += cpu_game[i];
        s_render += cpu_render[i];
        s_gpu += gpu[i];
        s_delta += delta[i];
        if (gpu[i] > cpu_main[i])
            gpu_bound++;
    }

    out_sums[0] = s_main;
    out_sums[1] = s_game;
    out_sums[2] = s_render;
    out_sums[3] = s_gpu;
    out_sums[4] = s_delta;
    *out_gpu_bound = gpu_bound;
    return count;
}

/*
 * Kernel 7: ZoneAmbienceSystem.ZoneAmbienceUpdateJob.
 * Layout: ZoneAmbienceCell = { float m_Accumulator[20], float m_Value[20] } (160 bytes).
 * Bit-exact: m_Value = m_Accumulator; m_Accumulator = 0.
 */
__declspec(dllexport) int32_t bfps_zone_ambience_swap_avx2(float* cells, int32_t count)
{
    if (!cells || count <= 0)
        return 0;

    const __m256 v_zero256 = _mm256_setzero_ps();
    const __m128 v_zero128 = _mm_setzero_ps();

    for (int32_t i = 0; i < count; i++)
    {
        float* p = cells + (size_t)i * 40u;
        __m256 a0 = _mm256_loadu_ps(p);
        __m256 a1 = _mm256_loadu_ps(p + 8);
        __m128 a2 = _mm_loadu_ps(p + 16);

        _mm256_storeu_ps(p + 20, a0);
        _mm256_storeu_ps(p + 28, a1);
        _mm_storeu_ps(p + 36, a2);

        _mm256_storeu_ps(p, v_zero256);
        _mm256_storeu_ps(p + 8, v_zero256);
        _mm_storeu_ps(p + 16, v_zero128);
    }

    return count;
}

/*
 * Kernel 8: WindTextureSystem.WindTextureJob.
 * Copies count float2 elements (count * 2 floats) using 4x unrolled 256-bit AVX2.
 */
__declspec(dllexport) int32_t bfps_copy_float2_avx2(const float* src, float* dst, int32_t count)
{
    if (!src || !dst || count <= 0)
        return 0;

    int32_t total_floats = count * 2;
    int32_t i = 0;
    for (; i + 32 <= total_floats; i += 32)
    {
        __m256 v0 = _mm256_loadu_ps(src + i);
        __m256 v1 = _mm256_loadu_ps(src + i + 8);
        __m256 v2 = _mm256_loadu_ps(src + i + 16);
        __m256 v3 = _mm256_loadu_ps(src + i + 24);
        _mm256_storeu_ps(dst + i, v0);
        _mm256_storeu_ps(dst + i + 8, v1);
        _mm256_storeu_ps(dst + i + 16, v2);
        _mm256_storeu_ps(dst + i + 24, v3);
    }
    for (; i + 8 <= total_floats; i += 8)
    {
        _mm256_storeu_ps(dst + i, _mm256_loadu_ps(src + i));
    }
    for (; i < total_floats; i++)
    {
        dst[i] = src[i];
    }

    return count;
}

static inline __m128i div_pow2_trunc_epi32_128(__m128i x, int shift)
{
    __m128i sign = _mm_srai_epi32(x, 31);
    __m128i bias = _mm_srli_epi32(sign, 32 - shift);
    return _mm_srai_epi32(_mm_add_epi32(x, bias), shift);
}

static inline __m128i gw_poll_delta_4_avx2(__m128i a1, __m128i p1, __m128i a2, __m128i p2)
{
    __m128i zero = _mm_setzero_si128();
    __m128i num2 = _mm_add_epi32(a1, a2);
    __m128i pos_mask = _mm_cmpgt_epi32(num2, zero);

    __m256d d_a1 = _mm256_cvtepi32_pd(a1);
    __m256d d_num = _mm256_cvtepi32_pd(_mm_add_epi32(p1, p2));
    __m256d d_den = _mm256_cvtepi32_pd(_mm_max_epi32(num2, _mm_set1_epi32(1)));
    __m128i ratio = _mm256_cvttpd_epi32(_mm256_div_pd(_mm256_mul_pd(d_a1, d_num), d_den));
    ratio = _mm_and_si128(ratio, pos_mask);

    __m128i raw = div_pow2_trunc_epi32_128(_mm_sub_epi32(ratio, p1), 2);
    __m128i lo = div_pow2_trunc_epi32_128(_mm_sub_epi32(p2, a2), 2);
    __m128i hi = div_pow2_trunc_epi32_128(_mm_sub_epi32(a1, p1), 2);
    return _mm_min_epi32(_mm_max_epi32(raw, lo), hi);
}

static inline void gw_handle_pollution_scalar(const int16_t* map, int32_t i1, int32_t i2, int32_t* tmp_xy)
{
    int32_t a1 = map[i1 * 3];
    int32_t p1 = map[i1 * 3 + 1];
    int32_t a2 = map[i2 * 3];
    int32_t p2 = map[i2 * 3 + 1];
    int32_t num2 = a1 + a2;
    if (num2 == 0)
        return;

    int32_t num = p1 + p2;
    int32_t target = (num2 > 0) ? ((a1 * num) / num2) : 0;
    int32_t d = (target - p1) / 4;
    int32_t lo = -(a2 - p2) / 4;
    int32_t hi = (a1 - p1) / 4;
    if (d < lo) d = lo;
    if (d > hi) d = hi;

    tmp_xy[i1 * 2 + 1] += d;
    tmp_xy[i2 * 2 + 1] -= d;
}

static inline void gw_handle_flow_scalar(const int16_t* map, int32_t i1, int32_t i2, int32_t* tmp_xy)
{
    int32_t a1 = map[i1 * 3];
    int32_t p1 = map[i1 * 3 + 1];
    int32_t m1 = map[i1 * 3 + 2];
    int32_t a2 = map[i2 * 3];
    int32_t p2 = map[i2 * 3 + 1];
    int32_t m2 = map[i2 * 3 + 2];

    int32_t t1x = tmp_xy[i1 * 2];
    int32_t t1y = tmp_xy[i1 * 2 + 1];
    int32_t t2x = tmp_xy[i2 * 2];
    int32_t t2y = tmp_xy[i2 * 2 + 1];

    if ((a1 | a2 | m1 | m2 | p1 | p2 | t1x | t1y | t2x | t2y) == 0)
        return;

    float num = (a1 + t1x != 0) ? (1.0f * (float)(p1 + t1y) / (float)(a1 + t1x)) : 0.0f;
    float num2 = (a2 + t2x != 0) ? (1.0f * (float)(p2 + t2y) / (float)(a2 + t2x)) : 0.0f;
    int32_t num3 = a1 - m1;
    int32_t num4 = (a2 - m2 - num3) / 4;
    int32_t lo = -a1 / 4;
    int32_t hi = a2 / 4;
    if (num4 < lo) num4 = lo;
    if (num4 > hi) num4 = hi;

    int32_t num5 = 0;
    if (num4 > 0)
        num5 = (int32_t)((float)num4 * num2);
    else if (num4 < 0)
        num5 = (int32_t)((float)num4 * num);

    tmp_xy[i1 * 2] = t1x + num4;
    tmp_xy[i2 * 2] = t2x - num4;
    tmp_xy[i1 * 2 + 1] = t1y + num5;
    tmp_xy[i2 * 2 + 1] = t2y - num5;
}

static inline int gw_block_all_zero_8(const int16_t* map, const int32_t* tmp_xy, int32_t idx)
{
    /* 8 GroundWater cells = 24 int16 = 48 bytes; 8 tmp_xy = 16 int32 = 64 bytes. */
    const int16_t* mp = map + (size_t)idx * 3u;
    const int32_t* tp = tmp_xy + (size_t)idx * 2u;
    __m256i m0 = _mm256_loadu_si256((const __m256i*)mp);
    __m128i m1 = _mm_loadu_si128((const __m128i*)(mp + 16));
    __m256i t0 = _mm256_loadu_si256((const __m256i*)tp);
    __m256i t1 = _mm256_loadu_si256((const __m256i*)(tp + 8));
    __m256i any256 = _mm256_or_si256(m0, _mm256_or_si256(t0, t1));
    return _mm256_testz_si256(any256, any256) && _mm_testz_si128(m1, m1);
}

/*
 * Kernel 9: GroundWaterSystem.GroundWaterTickJob (100% bit-exact with vanilla CS2 1.7).
 * Layout: GroundWater = { int16_t m_Amount, int16_t m_Polluted, int16_t m_Max } (6 bytes).
 * tmp_xy: caller-allocated size * size * 2 int32 scratch buffer.
 */
__declspec(dllexport) int32_t bfps_ground_water_step_avx2(
    int16_t* map,
    int32_t size,
    float replenish,
    int32_t purification,
    int32_t* tmp_xy)
{
    if (!map || !tmp_xy || size < 16 || size > 1024 || (size & 15) != 0)
        return 0;

    const int32_t count = size * size;
    const int32_t tmp_ints = count * 2;
    const __m256i v_zero_i = _mm256_setzero_si256();
    for (int32_t i = 0; i < tmp_ints; i += 8)
    {
        _mm256_storeu_si256((__m256i*)(tmp_xy + i), v_zero_i);
    }

    /* Pass 1A: Horizontal HandlePollution edges using 256-bit double-precision exact division */
    for (int32_t y = 0; y < size; y++)
    {
        int32_t row = y * size;
        int32_t x = 0;
        for (; x + 4 <= size - 1; x += 4)
        {
            int32_t i0 = row + x;
            int32_t a1_arr[4] = { map[i0 * 3], map[(i0 + 1) * 3], map[(i0 + 2) * 3], map[(i0 + 3) * 3] };
            int32_t a2_arr[4] = { map[(i0 + 1) * 3], map[(i0 + 2) * 3], map[(i0 + 3) * 3], map[(i0 + 4) * 3] };
            if ((a1_arr[0] | a1_arr[1] | a1_arr[2] | a1_arr[3] |
                 a2_arr[0] | a2_arr[1] | a2_arr[2] | a2_arr[3]) == 0)
                continue;

            int32_t p1_arr[4] = { map[i0 * 3 + 1], map[(i0 + 1) * 3 + 1], map[(i0 + 2) * 3 + 1], map[(i0 + 3) * 3 + 1] };
            int32_t p2_arr[4] = { map[(i0 + 1) * 3 + 1], map[(i0 + 2) * 3 + 1], map[(i0 + 3) * 3 + 1], map[(i0 + 4) * 3 + 1] };

            __m128i d = gw_poll_delta_4_avx2(
                _mm_loadu_si128((const __m128i*)a1_arr),
                _mm_loadu_si128((const __m128i*)p1_arr),
                _mm_loadu_si128((const __m128i*)a2_arr),
                _mm_loadu_si128((const __m128i*)p2_arr));
            int32_t d_arr[4];
            _mm_storeu_si128((__m128i*)d_arr, d);

            tmp_xy[i0 * 2 + 1] += d_arr[0];
            tmp_xy[(i0 + 1) * 2 + 1] += d_arr[1] - d_arr[0];
            tmp_xy[(i0 + 2) * 2 + 1] += d_arr[2] - d_arr[1];
            tmp_xy[(i0 + 3) * 2 + 1] += d_arr[3] - d_arr[2];
            tmp_xy[(i0 + 4) * 2 + 1] -= d_arr[3];
        }
        for (; x < size - 1; x++)
        {
            gw_handle_pollution_scalar(map, row + x, row + x + 1, tmp_xy);
        }
    }

    /* Pass 1B: Vertical HandlePollution edges */
    for (int32_t y = 0; y < size - 1; y++)
    {
        int32_t row = y * size;
        int32_t row_dn = (y + 1) * size;
        for (int32_t x = 0; x < size; x += 4)
        {
            int32_t i0 = row + x;
            int32_t j0 = row_dn + x;
            int32_t a1_arr[4] = { map[i0 * 3], map[(i0 + 1) * 3], map[(i0 + 2) * 3], map[(i0 + 3) * 3] };
            int32_t a2_arr[4] = { map[j0 * 3], map[(j0 + 1) * 3], map[(j0 + 2) * 3], map[(j0 + 3) * 3] };
            if ((a1_arr[0] | a1_arr[1] | a1_arr[2] | a1_arr[3] |
                 a2_arr[0] | a2_arr[1] | a2_arr[2] | a2_arr[3]) == 0)
                continue;

            int32_t p1_arr[4] = { map[i0 * 3 + 1], map[(i0 + 1) * 3 + 1], map[(i0 + 2) * 3 + 1], map[(i0 + 3) * 3 + 1] };
            int32_t p2_arr[4] = { map[j0 * 3 + 1], map[(j0 + 1) * 3 + 1], map[(j0 + 2) * 3 + 1], map[(j0 + 3) * 3 + 1] };

            __m128i d = gw_poll_delta_4_avx2(
                _mm_loadu_si128((const __m128i*)a1_arr),
                _mm_loadu_si128((const __m128i*)p1_arr),
                _mm_loadu_si128((const __m128i*)a2_arr),
                _mm_loadu_si128((const __m128i*)p2_arr));
            int32_t d_arr[4];
            _mm_storeu_si128((__m128i*)d_arr, d);

            tmp_xy[i0 * 2 + 1] += d_arr[0];
            tmp_xy[j0 * 2 + 1] -= d_arr[0];
            tmp_xy[(i0 + 1) * 2 + 1] += d_arr[1];
            tmp_xy[(j0 + 1) * 2 + 1] -= d_arr[1];
            tmp_xy[(i0 + 2) * 2 + 1] += d_arr[2];
            tmp_xy[(j0 + 2) * 2 + 1] -= d_arr[2];
            tmp_xy[(i0 + 3) * 2 + 1] += d_arr[3];
            tmp_xy[(j0 + 3) * 2 + 1] -= d_arr[3];
        }
    }

    /* Pass 2: HandleFlow in exact vanilla row-major order with 256-bit AVX2 dry-region skip */
    for (int32_t y = 0; y < size; y++)
    {
        int32_t row = y * size;
        int32_t x = 0;
        if (y < size - 1)
        {
            for (; x + 8 < size; x += 8)
            {
                int32_t i0 = row + x;
                if (gw_block_all_zero_8(map, tmp_xy, i0) &&
                    gw_block_all_zero_8(map, tmp_xy, i0 + 1) &&
                    gw_block_all_zero_8(map, tmp_xy, i0 + size))
                {
                    continue;
                }
                for (int32_t k = 0; k < 8; k++)
                {
                    int32_t idx = i0 + k;
                    gw_handle_flow_scalar(map, idx, idx + 1, tmp_xy);
                    gw_handle_flow_scalar(map, idx, idx + size, tmp_xy);
                }
            }
        }
        for (; x < size; x++)
        {
            int32_t idx = row + x;
            if (x < size - 1)
                gw_handle_flow_scalar(map, idx, idx + 1, tmp_xy);
            if (y < size - 1)
                gw_handle_flow_scalar(map, idx, idx + size, tmp_xy);
        }
    }

    /* Pass 3: Vectorized 8-wide replenish, purify, and clamp */
    const __m256 v_replenish = _mm256_set1_ps(replenish);
    const __m256i v_purify = _mm256_set1_epi32(purification);

    for (int32_t i = 0; i < count; i += 8)
    {
        int32_t a_arr[8], p_arr[8], m_arr[8], tx_arr[8], ty_arr[8];
        for (int32_t k = 0; k < 8; k++)
        {
            int32_t idx = i + k;
            a_arr[k] = map[idx * 3];
            p_arr[k] = map[idx * 3 + 1];
            m_arr[k] = map[idx * 3 + 2];
            tx_arr[k] = tmp_xy[idx * 2];
            ty_arr[k] = tmp_xy[idx * 2 + 1];
        }

        __m256i v_a = _mm256_loadu_si256((const __m256i*)a_arr);
        __m256i v_p = _mm256_loadu_si256((const __m256i*)p_arr);
        __m256i v_m = _mm256_loadu_si256((const __m256i*)m_arr);
        __m256i v_tx = _mm256_loadu_si256((const __m256i*)tx_arr);
        __m256i v_ty = _mm256_loadu_si256((const __m256i*)ty_arr);

        __m256i v_add = _mm256_cvttps_epi32(_mm256_ceil_ps(_mm256_mul_ps(v_replenish, _mm256_cvtepi32_ps(v_m))));
        __m256i v_new_a = _mm256_min_epi32(_mm256_add_epi32(_mm256_add_epi32(v_a, v_tx), v_add), v_m);
        __m256i v_new_p = _mm256_sub_epi32(_mm256_add_epi32(v_p, v_ty), v_purify);
        v_new_p = _mm256_min_epi32(_mm256_max_epi32(v_new_p, v_zero_i), v_new_a);

        _mm256_storeu_si256((__m256i*)a_arr, v_new_a);
        _mm256_storeu_si256((__m256i*)p_arr, v_new_p);

        for (int32_t k = 0; k < 8; k++)
        {
            int32_t idx = i + k;
            map[idx * 3] = (int16_t)a_arr[k];
            map[idx * 3 + 1] = (int16_t)p_arr[k];
        }
    }

    return count;
}

/*
 * Kernel 10: WindSimulationSystem.UpdateWindVelocityJob with 2D height deduplication.
 * Precomputed heights_2d[x + y * res_x] cuts redundant WaterUtils.SampleHeight calls by 43.6x.
 * Thread-safe across disjoint Z-slices (writes only m_Velocities in z, never mutates m_Pressure).
 */
__declspec(dllexport) int32_t bfps_wind_velocity_slice_avx2(
    float* cells,
    const float* heights_2d,
    int32_t res_x,
    int32_t res_y,
    int32_t res_z,
    int32_t z_start,
    int32_t z_end,
    float terrain_min_y,
    float terrain_max_y,
    float layer_height,
    float air_slowdown,
    float terrain_slowdown,
    float vertical_slowdown,
    float change_factor)
{
    if (!cells || !heights_2d || res_x < 2 || res_y < 2 || res_z < 2 || layer_height <= 1e-6f)
        return 0;

    if (z_start < 0) z_start = 0;
    if (z_end > res_z - 1) z_end = res_z - 1;
    if (z_start >= z_end)
        return 0;

    const int32_t stride_z = res_x * res_y;
    const float inv_layer = 1.0f / layer_height;
    const float slow_diff = terrain_slowdown - air_slowdown;
    const float terrain_span = terrain_max_y - terrain_min_y;
    const float inv_res_z = 1.0f / (float)res_z;

    const __m256i v_stride_cell = _mm256_setr_epi32(0, 4, 8, 12, 16, 20, 24, 28);
    const __m256 v_zero = _mm256_setzero_ps();
    const __m256 v_one = _mm256_set1_ps(1.0f);
    const __m256 v_half = _mm256_set1_ps(0.5f);
    const __m256 v_layer = _mm256_set1_ps(layer_height);
    const __m256 v_inv_layer = _mm256_set1_ps(inv_layer);
    const __m256 v_air_slow = _mm256_set1_ps(air_slowdown);
    const __m256 v_slow_diff = _mm256_set1_ps(slow_diff);
    const __m256 v_vert_slow = _mm256_set1_ps(vertical_slowdown);
    const __m256 v_change = _mm256_set1_ps(change_factor);

    int32_t processed = 0;

    for (int32_t z = z_start; z < z_end; z++)
    {
        float cell_y = terrain_min_y + terrain_span * (((float)z + 0.5f) * inv_res_z);
        __m256 v_cell_y = _mm256_set1_ps(cell_y);

        float* slice = cells + (size_t)z * (size_t)stride_z * 4u;
        float* slice_z1 = slice + (size_t)stride_z * 4u;

        for (int32_t y = 0; y < res_y - 1; y++)
        {
            const float* h_row = heights_2d + (size_t)y * (size_t)res_x;
            const float* h_row_y1 = h_row + (size_t)res_x;
            float* row = slice + (size_t)y * (size_t)res_x * 4u;
            float* row_y1 = row + (size_t)res_x * 4u;
            float* row_z1 = slice_z1 + (size_t)y * (size_t)res_x * 4u;

            int32_t x = 0;
            for (; x + 8 <= res_x - 1; x += 8)
            {
                __m256 h00 = _mm256_loadu_ps(h_row + x);
                __m256 h01 = _mm256_loadu_ps(h_row_y1 + x);
                __m256 h10 = _mm256_loadu_ps(h_row + x + 1);

                __m256 num5 = _mm256_mul_ps(
                    _mm256_fmsub_ps(v_half, _mm256_add_ps(v_layer, _mm256_add_ps(h00, h01)), v_cell_y),
                    v_inv_layer);
                num5 = _mm256_min_ps(_mm256_max_ps(num5, v_zero), v_one);

                __m256 num6 = _mm256_mul_ps(
                    _mm256_fmsub_ps(v_half, _mm256_add_ps(v_layer, _mm256_add_ps(h00, h10)), v_cell_y),
                    v_inv_layer);
                num6 = _mm256_min_ps(_mm256_max_ps(num6, v_zero), v_one);

                float* cur = row + (size_t)x * 4u;
                __m256 p  = _mm256_i32gather_ps(cur + 0, v_stride_cell, 4);
                __m256 vx = _mm256_i32gather_ps(cur + 1, v_stride_cell, 4);
                __m256 vy = _mm256_i32gather_ps(cur + 2, v_stride_cell, 4);
                __m256 vz = _mm256_i32gather_ps(cur + 3, v_stride_cell, 4);

                __m256 p_x1 = _mm256_i32gather_ps(cur + 4, v_stride_cell, 4);
                __m256 p_y1 = _mm256_i32gather_ps(row_y1 + (size_t)x * 4u, v_stride_cell, 4);
                __m256 p_z1 = _mm256_i32gather_ps(row_z1 + (size_t)x * 4u, v_stride_cell, 4);

                __m256 slow_x = _mm256_fmadd_ps(num6, v_slow_diff, v_air_slow);
                __m256 slow_y = _mm256_fmadd_ps(num5, v_slow_diff, v_air_slow);

                __m256 vx_new = _mm256_fmadd_ps(
                    _mm256_mul_ps(v_change, _mm256_sub_ps(v_one, num6)),
                    _mm256_sub_ps(p, p_x1),
                    _mm256_mul_ps(vx, slow_x));
                __m256 vy_new = _mm256_fmadd_ps(
                    _mm256_mul_ps(v_change, _mm256_sub_ps(v_one, num5)),
                    _mm256_sub_ps(p, p_y1),
                    _mm256_mul_ps(vy, slow_y));
                __m256 vz_new = _mm256_fmadd_ps(
                    v_change,
                    _mm256_sub_ps(p, p_z1),
                    _mm256_mul_ps(vz, v_vert_slow));

                float out_vx[8], out_vy[8], out_vz[8];
                _mm256_storeu_ps(out_vx, vx_new);
                _mm256_storeu_ps(out_vy, vy_new);
                _mm256_storeu_ps(out_vz, vz_new);

                for (int32_t k = 0; k < 8; k++)
                {
                    float* dst = cur + (size_t)k * 4u;
                    dst[1] = out_vx[k];
                    dst[2] = out_vy[k];
                    dst[3] = out_vz[k];
                }
            }

            for (; x < res_x - 1; x++)
            {
                float h00 = h_row[x];
                float h01 = h_row_y1[x];
                float h10 = h_row[x + 1];

                float num5 = (0.5f * (layer_height + h00 + h01) - cell_y) * inv_layer;
                if (num5 < 0.0f) num5 = 0.0f;
                if (num5 > 1.0f) num5 = 1.0f;

                float num6 = (0.5f * (layer_height + h00 + h10) - cell_y) * inv_layer;
                if (num6 < 0.0f) num6 = 0.0f;
                if (num6 > 1.0f) num6 = 1.0f;

                float* cur = row + (size_t)x * 4u;
                float p = cur[0];
                float p_x1 = cur[4];
                float p_y1 = row_y1[(size_t)x * 4u];
                float p_z1 = row_z1[(size_t)x * 4u];

                cur[1] = cur[1] * (air_slowdown + num6 * slow_diff) + change_factor * (1.0f - num6) * (p - p_x1);
                cur[2] = cur[2] * (air_slowdown + num5 * slow_diff) + change_factor * (1.0f - num5) * (p - p_y1);
                cur[3] = cur[3] * vertical_slowdown + change_factor * (p - p_z1);
            }
        }

        processed += stride_z;
    }

    return processed;
}
