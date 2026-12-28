# 04. Ma trận Truy vết Kiểm thử (Test Traceability Matrix) — 53/53 PASS

> Toàn bộ **53 ca kiểm thử tự động xUnit** chạy ở chế độ Headless (`dotnet test NBodySim.sln -c Release`).  
> **Quy tắc chất lượng:** Chuẩn AAA (`Arrange – Act – Assert`), **0 phép so sánh `==` trên số thực** (tất cả đều dùng dung sai $\varepsilon$), có **Mock/Stub chéo TV1 ↔ TV2** đầy đủ cho cả hai thành viên.

---

## 1. Tổng hợp Phân bổ Kiểm thử

| Tệp kiểm thử | Nhóm | Số ca | Kết quả |
| :--- | :--- | :---: | :---: |
| `Unit/DomainValueObjectTests.cs` | Unit — Domain / Value Objects (TV1 & TV2) | **9** | PASS |
| `Unit/IntegratorUnitTests.cs` | Unit — ODE Integrators & Runner + **Stub TV2** (TV1) | **10** | PASS |
| `Unit/ForceAndIoUnitTests.cs` | Unit — Forces, Factory, IO, Collisions + **Stub TV1** (TV2) | **17** | PASS |
| `Scientific/ScientificVerificationTests.cs` | Kiểm chứng Khoa học, Hội tụ, Seed & Benchmark (TV1↔TV2) | **17** | PASS |
| **Tổng cộng** | **Headless Automated Suite** | **53** | **53/53 PASS** |

---

## 2. Danh sách Truy vết Đầy đủ (`TC-01` → `TC-53`)

### A. `DomainValueObjectTests.cs` (9 ca)
| TC-ID | Tên hàm kiểm thử | TV | Loại / Trọng tâm | KQ |
| :---: | :--- | :---: | :--- | :---: |
| `TC-01` | `Vector3D_ArithmeticAndCrossProduct_MatchesMathDefinitionWithinTolerance` | Chung | Toán tử vector, dung sai $\varepsilon$ | PASS |
| `TC-02` | `Vector3D_NonFiniteComponent_ThrowsNumericalInstabilityException` | Chung | Chặn `NaN`/`Infinity` | PASS |
| `TC-03` | `Mass_NonPositiveOrNaN_ThrowsOutOfDomainParameterException(0)` | Chung | BVA: $m = 0$ | PASS |
| `TC-04` | `Mass_NonPositiveOrNaN_ThrowsOutOfDomainParameterException(-1.5)` | Chung | EP: $m < 0$ | PASS |
| `TC-05` | `Mass_NonPositiveOrNaN_ThrowsOutOfDomainParameterException(NaN)` | Chung | Bệnh lý số: `NaN` | PASS |
| `TC-06` | `SimulationConfig_InvalidTimeStepOrTheta_ThrowsOutOfDomainParameterException` | Chung | Validate tham số cấu hình | PASS |
| `TC-07` | `SimulationModel_BodiesCollection_IsReadOnlyAndDefensivelyCloned` | TV1 | Encapsulation & `DeepClone()` | PASS |
| `TC-08` | `BoundingBox3D_SubOctant_PartitionsSpaceCorrectly` | TV2 | Chia 8 octant không gian 3D | PASS |
| `TC-09` | `OrbitalElements_CircularOrbit_ComputesExactPeriodAndEccentricity` | TV1 | Nghiệm chuẩn Kepler tròn | PASS |

### B. `IntegratorUnitTests.cs` (10 ca — TV1 dùng Stub TV2)
| TC-ID | Tên hàm kiểm thử | TV | Mock / Stub sử dụng | KQ |
| :---: | :--- | :---: | :--- | :---: |
| `TC-10` | `ExplicitEuler_ConstantAcceleration_MatchesFirstOrderFormula` | TV1 | `StubConstantForceCalculator` | PASS |
| `TC-11` | `VelocityVerlet_ConstantAcceleration_MatchesExactKinematicsWithinMachinePrecision` | TV1 | `StubConstantForceCalculator` | PASS |
| `TC-12` | `Rk4Integrator_HarmonicOscillator_MatchesCosineAnalyticalSolutionWithinTolerance` | TV1 | `StubHarmonicForceCalculator` | PASS |
| `TC-13` | `AbstractOdeIntegrator_InvalidDt_ThrowsOutOfDomainParameterException(0)` | TV1 | BVA: $\Delta t = 0$ | PASS |
| `TC-14` | `AbstractOdeIntegrator_InvalidDt_ThrowsOutOfDomainParameterException(-0.01)` | TV1 | EP: $\Delta t < 0$ | PASS |
| `TC-15` | `AbstractOdeIntegrator_InvalidDt_ThrowsOutOfDomainParameterException(NaN)` | TV1 | Bệnh lý số: `NaN` | PASS |
| `TC-16` | `SimulationRunner_StepOnceAndReset_NotifiesObserverAccurately` | TV1 | `SpySimulationObserver`, `StubConstantForceCalculator` | PASS |
| `TC-17` | `SimulationRunner_RuntimeSwapStrategy_SwitchesIntegratorWithoutResettingModel` | TV1 | `StubHarmonicForceCalculator` (Strategy Swap) | PASS |
| `TC-18` | `SimulationRunner_FaultDuringStep_NotifiesObserverOnFault` | TV1 | `StubNaNForceCalculator`, `SpySimulationObserver` | PASS |
| `TC-19` | `VelocityVerlet_ResetInternalState_ClearsAccelerationCacheSafely` | TV1 | `StubHarmonicForceCalculator` | PASS |

### C. `ForceAndIoUnitTests.cs` (17 ca — TV2 dùng Stub TV1)
| TC-ID | Tên hàm kiểm thử | TV | Trọng tâm / Mock | KQ |
| :---: | :--- | :---: | :--- | :---: |
| `TC-20` | `DirectSumForce_NewtonThirdLaw_TotalMomentumRateOfChangeIsZero` | TV2 | Đối xứng Newton III | PASS |
| `TC-21` | `DirectSumForce_CoincidentBodiesWithoutSoftening_ThrowsSingularConfigurationException` | TV2 | Ca kỳ dị $r=0, \varepsilon=0$ | PASS |
| `TC-22` | `BarnesHutForce_ZeroTheta_MatchesDirectSumWithinMachineTolerance` | TV2 | $\theta = 0$ khớp `DirectSum` | PASS |
| `TC-23` | `BarnesHutForce_CrossModuleLsp_WorksSeamlesslyInsideTv1Integrators` | TV1↔TV2 | **Cross-Module LSP** | PASS |
| `TC-24` | `DefaultSolverFactory_OcpExtension_RegistersNewIntegratorWithoutModifyingFactoryCode` | TV1 | Chứng minh **OCP** | PASS |
| `TC-25` | `JsonPresetRepository_SaveAndLoadConfig_RoundTripsExactly` | TV2 | Round-trip `config.json` | PASS |
| `TC-26` | `JsonPresetRepository_CorruptedJson_ThrowsOutOfDomainParameterException` | TV2 | JSON lỗi / hỏng cấu trúc | PASS |
| `TC-27` | `CsvExporter_CapturesSteps_WritesMatchingCsvRowsWithoutNaN` | TV2 | Xuất CSV chuẩn, 0 `NaN` | PASS |
| `TC-28` | `SimulationModel_AddBody_AddsDefensivelyAndComputesOrbitalElements` | TV1 | Sandbox thêm thiên thể | PASS |
| `TC-29` | `JsonPresetRepository_SaveAndLoadPreset_RoundTripsCustomScene` | TV2 | Round-trip preset tùy chỉnh | PASS |
| `TC-30` | `AllShippedPresets_LoadAndValidate_NormalPresetsStepCleanlyAndDegenerateThrows` | TV2 | Kiểm 6 preset + ca suy biến | PASS |
| `TC-31` | `CsvExporter_ConcurrentStepsAndExport_IsThreadSafe` | TV2 | An toàn đa luồng | PASS |
| `TC-32` | `SimulationModel_ResolveCollisions_ConservesMassAndLinearMomentum` | TV1 | Va chạm bảo toàn $m, \mathbf{p}$ | PASS |
| `TC-33` | `SimulationModel_UpdateAndRemoveBody_MaintainsInvariants` | TV1 | Inspector sửa/xóa, giữ $N \ge 2$ | PASS |
| `TC-34` | `BarnesHutForce_IsolatedWithStubIntegrator_ComputesBalancedAccelerationsViaContract` | TV2 | **`StubRecordingIntegrator`** (Mock TV1) | PASS |
| `TC-35` | `CsvExporter_IsolatedWithStubIntegratorAndSpy_CapturesStepsAndResetsCleanly` | TV2 | **`StubRecordingIntegrator` + `SpySimulationObserver`** | PASS |
| `TC-36` | `PlummerClusterGenerator_WithStubRng_InvokesRngContractAndCentersMomentum` | TV2 | **`StubSequenceRng`** (Mock `IRng`) | PASS |

### D. `ScientificVerificationTests.cs` (17 ca)
| TC-ID | Tên hàm kiểm thử | TV | Đại lượng / Nguồn đối chứng | KQ |
| :---: | :--- | :---: | :--- | :---: |
| `TC-37` | `CircularTwoBody_OneFullKeplerPeriod_ReturnsToInitialPositionWithinTolerance` | TV1↔TV2 | Chu kỳ Kepler $T = 1\text{ yr}$ | PASS |
| `TC-38` | `EllipticKeplerOrbit_Eccentricity06_ConservesEnergyAndAngularMomentum` | TV1↔TV2 | Bảo toàn $E, \mathbf{L}$ ($e=0.6$) | PASS |
| `TC-39` | `Figure8ThreeBody_OnePeriod_ConservesZeroAngularMomentumAndEnergy` | TV1↔TV2 | Chenciner–Montgomery Figure-8 | PASS |
| `TC-40` | `LongTermEnergyConservation_VelocityVerletOutperformsExplicitEuler` | TV1 | Verlet vượt trội Euler | PASS |
| `TC-41` | `EmpiricalConvergenceOrder_HalvingTimeStep_MatchesTheoreticalOrderP("ExplicitEuler", p=1)` | TV1 | Bậc hội tụ $p \approx 1$ | PASS |
| `TC-42` | `EmpiricalConvergenceOrder_HalvingTimeStep_MatchesTheoreticalOrderP("VelocityVerlet", p=2)` | TV1 | Bậc hội tụ $p \approx 2$ | PASS |
| `TC-43` | `EmpiricalConvergenceOrder_HalvingTimeStep_MatchesTheoreticalOrderP("Yoshida4", p=4)` | TV1 | Bậc hội tụ $p \approx 4$ | PASS |
| `TC-44` | `EmpiricalConvergenceOrder_HalvingTimeStep_MatchesTheoreticalOrderP("RK4", p=4)` | TV1 | Bậc hội tụ $p \approx 4$ | PASS |
| `TC-45` | `BarnesHutApproximation_Theta05_StaysWithinAcceptableForceAccuracyVsDirectSum` | TV2 | Độ chính xác xấp xỉ $\theta = 0.5$ | PASS |
| `TC-46` | `DeterministicSeedReproducibility_TwoIndependentRunsWithSameSeed_MatchBitExact` | TV2 | Tái lập Seed bit-exact | PASS |
| `TC-47` | `MultiSizeBenchmark_FourProblemSizes_BarnesHutScalesBetterThanDirectSumAtLargeN` | TV2 | Benchmark 4 cỡ $N$ | PASS |
| `TC-48` | `Yoshida4_LongTermSymplecticConservation_OutperformsExplicitEuler` | TV1 | Bảo toàn Symplectic bậc 4 | PASS |
| `TC-49` | `SymplecticTimeReversibility_ReverseVelocities_ReturnsToInitialState("VelocityVerlet")` | TV1 | Thuận nghịch thời gian Verlet | PASS |
| `TC-50` | `SymplecticTimeReversibility_ReverseVelocities_ReturnsToInitialState("Yoshida4")` | TV1 | Thuận nghịch thời gian Yoshida4 | PASS |
| `TC-51` | `SolarSystemWithMoon_TwoLunarOrbits_MoonRemainsBoundAroundEarthWithCorrectPeriod` | TV1↔TV2 | Hệ Mặt Trời + Mặt Trăng ($T \in [25, 30]$ ngày) | PASS |
| `TC-52` | `Rkf45Adaptive_HighEccentricityComet_ConservesEnergyAndAdaptsSubsteps` | TV1 | Sao chổi tâm sai cao thích nghi | PASS |
| `TC-53` | `Rkf45Adaptive_CircularTwoBody_MatchesAnalyticalOrbitWithinTolerance` | TV1 | RKF45 khớp nghiệm Kepler | PASS |

---

## 3. Các Điểm Tiêm Lỗi Sống (Live Fault-Injection / Mutation Check)

| Lỗi cố ý tiêm vào mã lõi | Nhóm test lập tức chuyển **FAIL đỏ** |
| :--- | :--- |
| Đảo dấu lực hấp dẫn trong `DirectSumForceCalculator` | `TC-20`, `TC-37`, `TC-38`, `TC-39`, `TC-51` |
| Sai trọng số `k2`/`k3` trong `Rk4Integrator` | `TC-12`, `TC-44` |
| Bỏ kiểm tra `denom <= 0` khi $\varepsilon = 0$ trong `DirectSumForceCalculator` | `TC-21`, `TC-30` |
| Bỏ truyền `Seed` vào `DeterministicRng` / `PlummerClusterGenerator` | `TC-36`, `TC-46` |
| Phá điều kiện `s / d < _theta` trong `BarnesHutForceCalculator` | `TC-22`, `TC-45`, `TC-47` |
