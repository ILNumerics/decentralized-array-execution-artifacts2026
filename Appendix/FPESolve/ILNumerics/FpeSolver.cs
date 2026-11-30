// Fokker-Planck equation (FPE) solver via matrix continued fractions: a real-world application workload.
// One sample = the full application loop: n frequencies wt, each solving 31 continued-fraction terms with
// linsolve on 71 x 71 complex matrices, collecting a [36 x n] complex result.
//
// The numerical code is the same in all variants. SolveFPE_Seq / Seq / ParFor run with the Accelerator
// disabled (//ILN(enabled=false)); SolveFPE_Acc / Acc are the identical code, compiled by ILNumerics Accelerator.
using ILNumerics;
using static ILNumerics.Globals;
using static ILNumerics.ILMath;

namespace FPESolve {
    public static class FpeSolver {
        public const double KsiAc = 34.0, KsiDc = 0.0, Sigma = 0.0;
        public const uint HarmonicsCount = 35, TermsCount = 31;
        public const int ResultLength = (int)HarmonicsCount + 1; // 36

        //ILN(enabled=false)

        /// <summary>Plain sequential loop over all frequencies (baseline, no Accelerator).</summary>
        public static RetArray<complex> Seq(int n) {
            using (Scope.Enter()) {
                Array<double> wt = linspace(0.5, 1.5, n);
                Array<complex> resultBuffer = zeros<complex>(ResultLength, n);
                for (var i = 0; i < n; i++) {
                    Array<complex> result = SolveFPE_Seq(wt.GetValue(i), KsiAc, KsiDc, Sigma, HarmonicsCount, TermsCount);
                    resultBuffer[full, i] = result;
                }
                return resultBuffer;
            }
        }

        /// <summary>Manual parallelization: Parallel.For over the frequencies (no Accelerator).</summary>
        public static RetArray<complex> ParFor(int n) {
            using (Scope.Enter()) {
                Array<double> wt = linspace(0.5, 1.5, n);
                Array<complex> resultBuffer = zeros<complex>(ResultLength, n);
                Parallel.For(0, n, i => {
                    using (Scope.Enter()) {
                        Array<complex> result = SolveFPE_Seq(wt.GetValue(i), KsiAc, KsiDc, Sigma, HarmonicsCount, TermsCount);
                        resultBuffer[full, i] = result;
                    }
                });
                return resultBuffer;
            }
        }

        public static RetArray<complex> SolveFPE_Seq(double wt, double ksiAc, double ksiDc, double sigma, uint harmonicsCount, uint termsCount) {
            using (Scope.Enter()) {
                var harmsLength = (2 * harmonicsCount) + 1;
                Array<double> orderH = arange(-harmonicsCount, 1.0, (double)harmonicsCount);

                Array<complex> initialHarms = zeros<complex>(harmsLength, 1);
                initialHarms[harmonicsCount] = new complex(0.5, 0.0);

                Array<complex> couplingComplex = tocomplex(
                    diag(ksiDc * ones(harmsLength, 1))
                    + diag(ksiAc / 2.0 * ones(harmsLength - 1, 1), 1)
                    + diag(ksiAc / 2.0 * ones(harmsLength - 1, 1), -1));

                Array<complex> spec = zeros<complex>(harmsLength, harmsLength);
                for (var ii = termsCount; ii > 0; ii--) {
                    var effectiveRate = 1.0 + (sigma * ii * (ii + 1.0) / (((2.0 * ii) + 1.0) * ((2.0 * ii) + 3.0)));
                    Array<complex> alpha = diag(ccomplex(effectiveRate, 2.0 * wt / (ii * (ii + 1)) * orderH));
                    var fieldCouplingUp = 1.0 / ((2.0 * ii) + 3.0);
                    var fieldCouplingDown = 1.0 / ((2.0 * ii) - 1.0);
                    Array<complex> beta = couplingComplex * new complex(fieldCouplingUp, 0.0);
                    Array<complex> gamma = couplingComplex * new complex(fieldCouplingDown, 0.0);
                    Array<complex> lhs = (ii == termsCount) ? alpha : alpha + multiply(beta, spec);
                    spec.a = linsolve(lhs, gamma);
                }

                Array<complex> specScaled = multiply(spec, initialHarms)[r(harmonicsCount, end)];
                specScaled[r(1, end)] = specScaled[r(1, end)] * new complex(2.0, 0.0);
                return new complex(2.0 / 3.0, 0.0) * specScaled;
            }
        }

        //ILN(enabled=true)

        /// <summary>The unchanged sequential loop, compiled by ILNumerics Accelerator: no manual parallelization.</summary>
        public static RetArray<complex> Acc(int n) {
            using (Scope.Enter()) {
                Array<double> wt = linspace(0.5, 1.5, n);
                Array<complex> resultBuffer = zeros<complex>(ResultLength, n);
                for (var i = 0; i < n; i++) {
                    Array<complex> result = SolveFPE_Acc(wt.GetValue(i), KsiAc, KsiDc, Sigma, HarmonicsCount, TermsCount);
                    resultBuffer[full, i] = result;
                }
                return resultBuffer;
            }
        }

        public static RetArray<complex> SolveFPE_Acc(double wt, double ksiAc, double ksiDc, double sigma, uint harmonicsCount, uint termsCount) {
            using (Scope.Enter()) {
                var harmsLength = (2 * harmonicsCount) + 1;
                Array<double> orderH = arange(-harmonicsCount, 1.0, (double)harmonicsCount);

                Array<complex> initialHarms = zeros<complex>(harmsLength, 1);
                initialHarms[harmonicsCount] = new complex(0.5, 0.0);

                Array<complex> couplingComplex = tocomplex(
                    diag(ksiDc * ones(harmsLength, 1))
                    + diag(ksiAc / 2.0 * ones(harmsLength - 1, 1), 1)
                    + diag(ksiAc / 2.0 * ones(harmsLength - 1, 1), -1));

                Array<complex> spec = zeros<complex>(harmsLength, harmsLength);
                for (var ii = termsCount; ii > 0; ii--) {
                    var effectiveRate = 1.0 + (sigma * ii * (ii + 1.0) / (((2.0 * ii) + 1.0) * ((2.0 * ii) + 3.0)));
                    Array<complex> alpha = diag(ccomplex(effectiveRate, 2.0 * wt / (ii * (ii + 1)) * orderH));
                    var fieldCouplingUp = 1.0 / ((2.0 * ii) + 3.0);
                    var fieldCouplingDown = 1.0 / ((2.0 * ii) - 1.0);
                    Array<complex> beta = couplingComplex * new complex(fieldCouplingUp, 0.0);
                    Array<complex> gamma = couplingComplex * new complex(fieldCouplingDown, 0.0);
                    Array<complex> lhs = (ii == termsCount) ? alpha : alpha + multiply(beta, spec);
                    spec.a = linsolve(lhs, gamma);
                }

                Array<complex> specScaled = multiply(spec, initialHarms)[r(harmonicsCount, end)];
                specScaled[r(1, end)] = specScaled[r(1, end)] * new complex(2.0, 0.0);
                return new complex(2.0 / 3.0, 0.0) * specScaled;
            }
        }

        //ILN(enabled=false)
    }
}
