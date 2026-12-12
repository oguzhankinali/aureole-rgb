namespace Aureole.Core.Audio;

/// <summary>In-place iterative radix-2 FFT. Small and dependency-free; the analyzer only needs magnitudes.</summary>
public static class Fft
{
    public static void Transform(Span<double> real, Span<double> imaginary)
    {
        int n = real.Length;
        if (n != imaginary.Length || n == 0 || (n & (n - 1)) != 0)
            throw new ArgumentException("FFT length must be a power of two.");

        // Bit-reversal permutation.
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (real[i], real[j]) = (real[j], real[i]);
                (imaginary[i], imaginary[j]) = (imaginary[j], imaginary[i]);
            }
        }

        for (int size = 2; size <= n; size <<= 1)
        {
            double angle = -2 * Math.PI / size;
            double stepReal = Math.Cos(angle), stepImaginary = Math.Sin(angle);
            for (int start = 0; start < n; start += size)
            {
                double wReal = 1, wImaginary = 0;
                for (int k = 0; k < size / 2; k++)
                {
                    int even = start + k, odd = even + size / 2;
                    double tReal = wReal * real[odd] - wImaginary * imaginary[odd];
                    double tImaginary = wReal * imaginary[odd] + wImaginary * real[odd];
                    real[odd] = real[even] - tReal;
                    imaginary[odd] = imaginary[even] - tImaginary;
                    real[even] += tReal;
                    imaginary[even] += tImaginary;

                    double next = wReal * stepReal - wImaginary * stepImaginary;
                    wImaginary = wReal * stepImaginary + wImaginary * stepReal;
                    wReal = next;
                }
            }
        }
    }
}
