# 01. Sơ đồ Lớp UML Tổng thể — NBodySim_Nhom57_v2026

> **Phạm vi:** 01 sơ đồ UML duy nhất cho toàn dự án (`NBodySim.Core`, `NBodySim.IO`, `NBodySim.UI`), đồng bộ 100% mã nguồn nhánh `main`.  
> **Phân vùng trách nhiệm:**
> - **TV1 (Nguyễn Mạnh Tiến — `202418994`):** Integrators (5 bộ ODE + `AbstractOdeIntegrator`), `DefaultSolverFactory`, `SimulationRunner`, `BenchmarkRunner`, Value Objects động học.
> - **TV2 (Lê Nguyễn Hữu Nghĩa — `202418954`):** Forces (`DirectSum`, `BarnesHut`), `OctreeNode`, `BoundingBox3D`, `NBodySim.IO`, `WebView3DBridge`, cảnh 3D Three.js & tài liệu kiểm thử/kiến trúc.

---

## 1. Sơ đồ Lớp UML Tổng thể (Mermaid `classDiagram`)

```mermaid
classDiagram
    direction TB

    %% ===== EXCEPTIONS =====
    class Exception
    class NBodySimulationException {
        <<abstract>>
        +string ErrorCode
    }
    class OutOfDomainParameterException
    class SingularConfigurationException
    class NumericalInstabilityException

    Exception <|-- NBodySimulationException
    NBodySimulationException <|-- OutOfDomainParameterException
    NBodySimulationException <|-- SingularConfigurationException
    NBodySimulationException <|-- NumericalInstabilityException

    %% ===== INTERFACES =====
    class IIntegrator {
        <<interface>>
        +string Id
        +string Name
        +int ConvergenceOrderP
        +IForceCalculator ForceCalculator
        +Step(SimulationModel model, double dt) void
        +ResetInternalState() void
    }
    class IForceCalculator {
        <<interface>>
        +string Id
        +string Name
        +string ComplexityNotation
        +ComputeAccelerations(bodies, eps, G) Vector3D[]
    }
    class ISimulationObserver {
        <<interface>>
        +OnStepCompleted(SimulationModel model, EnergySnapshot snapshot) void
        +OnReset(SimulationModel model) void
        +OnFault(NBodySimulationException exception) void
    }
    class ISolverFactory {
        <<interface>>
        +CreateForceCalculator(SimulationConfig cfg) IForceCalculator
        +CreateIntegrator(SimulationConfig cfg, IForceCalculator fc) IIntegrator
    }
    class IPresetRepository {
        <<interface>>
        +ListPresets() IReadOnlyList~PresetDescriptor~
        +LoadPreset(string path) SimulationModel
        +SavePreset(string path, SimulationModel model) void
        +LoadConfig(string path) SimulationConfig
        +SaveConfig(string path, SimulationConfig cfg) void
    }
    class IRng {
        <<interface>>
        +int Seed
        +NextDouble() double
        +NextDouble(double min, double max) double
    }
    class PresetDescriptor {
        <<record>>
        +string DisplayName
        +string FilePath
    }

    %% ===== DOMAIN & VALUE OBJECTS =====
    class Vector3D {
        <<readonly struct>>
        +double X
        +double Y
        +double Z
        +Norm() double
        +NormSq() double
        +Cross(Vector3D other) Vector3D
        +Dot(Vector3D other) double
        +IsFinite() bool
    }
    class Mass {
        <<readonly struct>>
        +double SolarMasses
        +ToKilograms() double
    }
    class SofteningLength {
        <<readonly struct>>
        +double ValueAu
    }
    class BoundingBox3D {
        <<readonly struct>>
        +Vector3D Center
        +double HalfSize
        +Contains(Vector3D p) bool
        +GetOctantIndex(Vector3D p) int
        +CreateSubOctant(int index) BoundingBox3D
    }
    class EnergySnapshot {
        <<readonly record struct>>
        +int StepIndex
        +double Time
        +double KineticEnergy
        +double PotentialEnergy
        +Vector3D LinearMom
        +Vector3D AngMom
        +double StepElapsedMs
        +TotalEnergy() double
        +RelativeDrift(double e0) double
    }
    class OrbitalElements {
        <<readonly record struct>>
        +double SemiMajorAxisAu
        +double Eccentricity
        +FromState(Vector3D r, Vector3D v, double mu) OrbitalElements
        +OrbitalPeriodYears(double mu) double
    }
    class CollisionEvent {
        <<record>>
        +double Time
        +Vector3D Position
        +string SurvivorName
        +string AbsorbedName
        +double CombinedMassSolar
    }
    class BenchmarkResult {
        <<sealed>>
        +int BodyCount
        +double DirectSumMs
        +double BarnesHutMs
        +double MaxRelativeForceError
    }
    class OctreeNode {
        <<sealed>>
        +BoundingBox3D Bounds
        +double TotalMass
        +Vector3D CenterOfMass
        +bool IsLeaf
        +Insert(CelestialBody body) void
    }
    class CelestialBody {
        <<abstract>>
        -Vector3D _position
        -Vector3D _velocity
        +string Id
        +string Name
        +Mass Mass
        +string ColorHex
        +double VisualRadius
        +UpdateMass(Mass newMass) void
        +UpdateKinematics(Vector3D p, Vector3D v) void
        +KineticEnergy() double
        +LinearMomentum() Vector3D
        +AngularMomentum() Vector3D
        +BodyKind()* string
        +DeepClone()* CelestialBody
    }
    class Star {
        +double LuminositySolar
        +SurfaceTempK() double
        +BodyKind() string
        +DeepClone() CelestialBody
    }
    class Planet {
        +double RadiusAu
        +bool HasRings
        +string TextureKey
        +EscapeVelocityAuPerYear(double G) double
        +BodyKind() string
        +DeepClone() CelestialBody
    }
    class SimulationConfig {
        +string ExperimentName
        +string IntegratorId
        +string ForceCalcId
        +double StepSizeDt
        +double SofteningEps
        +double BarnesHutTheta
        +double GravityG
        +int MaxSteps
        +int RandomSeed
        +bool EnableCollisions
        +Validate() void
        +Clone() SimulationConfig
    }
    class SimulationModel {
        -List~CelestialBody~ _bodies
        -List~CelestialBody~ _initialBodies
        +SimulationConfig Config
        +double CurrentTime
        +int StepCount
        +IReadOnlyList~CelestialBody~ Bodies
        +AdvanceTime(double dt) void
        +ValidateFiniteState() void
        +ComputeSnapshot(double ms) EnergySnapshot
        +TryComputeOrbitalElements(...) bool
        +AddBody(CelestialBody body) void
        +UpdateBodyProperties(...) void
        +RemoveBody(string id) bool
        +ReverseVelocities() void
        +ResolveCollisions(double mult) IReadOnlyList~CollisionEvent~
        +ResetToInitial() void
    }

    CelestialBody <|-- Star
    CelestialBody <|-- Planet
    CelestialBody *-- Mass
    CelestialBody *-- Vector3D
    SimulationModel *-- CelestialBody : _bodies (DeepClone)
    SimulationModel *-- SimulationConfig
    OctreeNode *-- BoundingBox3D
    OctreeNode *-- OctreeNode : 8 children

    %% ===== TV1: INTEGRATORS & PATTERNS =====
    class AbstractOdeIntegrator {
        <<abstract>>
        #IForceCalculator _forceCalc
        +Step(SimulationModel model, double dt) void
        +ResetInternalState() void
        #AdvanceCore(SimulationModel model, double dt)* void
    }
    class ExplicitEulerIntegrator
    class VelocityVerletIntegrator
    class Yoshida4Integrator
    class Rk4Integrator
    class Rkf45Integrator
    class DefaultSolverFactory {
        -Dictionary _integrators
        -Dictionary _forceCalculators
        +RegisterIntegrator(id, creator) void
        +RegisterForceCalculator(id, creator) void
        +CreateForceCalculator(cfg) IForceCalculator
        +CreateIntegrator(cfg, fc) IIntegrator
    }

    IIntegrator <|.. AbstractOdeIntegrator
    AbstractOdeIntegrator <|-- ExplicitEulerIntegrator
    AbstractOdeIntegrator <|-- VelocityVerletIntegrator
    AbstractOdeIntegrator <|-- Yoshida4Integrator
    AbstractOdeIntegrator <|-- Rk4Integrator
    AbstractOdeIntegrator <|-- Rkf45Integrator
    AbstractOdeIntegrator o-- IForceCalculator : Strategy (Bridge TV1↔TV2)
    ISolverFactory <|.. DefaultSolverFactory

    %% ===== TV2: FORCES =====
    class DirectSumForceCalculator {
        +ComputeAccelerations(bodies, eps, G) Vector3D[]
    }
    class BarnesHutForceCalculator {
        +double Theta
        +IReadOnlyList~BoundingBox3D~ LastOctreeBoxes
        +ComputeAccelerations(bodies, eps, G) Vector3D[]
    }

    IForceCalculator <|.. DirectSumForceCalculator
    IForceCalculator <|.. BarnesHutForceCalculator
    BarnesHutForceCalculator ..> OctreeNode : builds per step

    %% ===== RUNNERS =====
    class SimulationRunner {
        -List~ISimulationObserver~ _observers
        -IIntegrator _integrator
        +SimulationModel Model
        +Subscribe(ISimulationObserver obs) void
        +Unsubscribe(ISimulationObserver obs) void
        +SetIntegrator(IIntegrator next) void
        +StepOnce() EnergySnapshot
        +RunAsync(...) Task
        +Reset() void
    }
    class BenchmarkRunner {
        +RunMultiSize(...) IReadOnlyList~BenchmarkResult~
    }

    SimulationRunner o-- IIntegrator : Strategy Context
    SimulationRunner o-- ISimulationObserver : Subject
    SimulationRunner --> SimulationModel
    BenchmarkRunner ..> IForceCalculator
    BenchmarkRunner ..> BenchmarkResult

    %% ===== IO LAYER =====
    class JsonPresetRepository
    class CsvExporter {
        -List~TelemetryRow~ _rows
        +CaptureInitial(SimulationModel model) void
        +ExportToCsv(string path) void
    }
    class DeterministicRng {
        +int Seed
        +NextDouble() double
        +NextDouble(double min, double max) double
    }
    class PlummerClusterGenerator {
        <<static>>
        +GenerateCluster(int n, SimulationConfig cfg, IRng rng) SimulationModel
    }

    IPresetRepository <|.. JsonPresetRepository
    ISimulationObserver <|.. CsvExporter
    IRng <|.. DeterministicRng
    PlummerClusterGenerator ..> IRng
    JsonPresetRepository ..> PresetDescriptor

    %% ===== UI LAYER =====
    class MainWindow {
        -SimulationRunner _runner
        -PlotManager _plots
        -WebView3DBridge _viewer3D
        -CsvExporter _csvExporter
        +OnStepCompleted(...) void
        +OnReset(...) void
        +OnFault(...) void
    }
    class PlotManager {
        +Initialize() void
        +RecordPoint(...) void
        +RefreshEnergy(...) void
        +RefreshAngMom(...) void
        +RenderSolverComparison(...) void
        +RenderConvergenceAndBenchmark(...) void
        +ExportAllChartsPng(...) void
    }
    class WebView3DBridge {
        +InitializeAsync(...) Task
        +PushFullScene(...) void
        +PushPositionFrame(...) void
        +PushViewerOptions(...) void
        +CaptureScreenshotAsync(...) Task
    }
    class AddBodyDialog
    class EditBodyDialog

    ISimulationObserver <|.. MainWindow
    MainWindow *-- PlotManager
    MainWindow *-- WebView3DBridge
    MainWindow o-- SimulationRunner
    MainWindow ..> AddBodyDialog
    MainWindow ..> EditBodyDialog
    MainWindow ..> DefaultSolverFactory
    MainWindow ..> JsonPresetRepository
    MainWindow ..> CsvExporter
```

---

## 2. Kiểm chứng 6 Quan hệ UML trong Mã nguồn

| STT | Quan hệ UML | Ký hiệu | Cặp lớp minh chứng | Giải thích vòng đời (Lifecycle) |
| :---: | :--- | :---: | :--- | :--- |
| 1 | **Generalization** (Kế thừa) | `<\|--` | `CelestialBody <\|-- Star`, `Planet`; `AbstractOdeIntegrator <\|-- Rk4Integrator` (+ 4 bộ ODE); `NBodySimulationException <\|-- 3 lớp con` | Quan hệ `IS-A` chặt chẽ, bảo toàn nguyên lý thay thế Liskov (LSP). |
| 2 | **Realization** (Thực thi hợp đồng) | `<\|..` | `AbstractOdeIntegrator`, `DirectSum/BarnesHutForceCalculator`, `DefaultSolverFactory`, `JsonPresetRepository`, `DeterministicRng`, `CsvExporter`, `MainWindow` | Tách biệt rõ hợp đồng giao tiếp (Interface) và cài đặt cụ thể. |
| 3 | **Composition** (Hợp thành chặt) | `*--` | `SimulationModel *-- CelestialBody`; `OctreeNode *-- OctreeNode`; `MainWindow *-- PlotManager`, `WebView3DBridge` | Vật chủ sở hữu trọn vòng đời vật con (`SimulationModel` tạo bản sao phòng thủ `DeepClone()` vào `_bodies` và `_initialBodies`). Khi hủy vật chủ, dữ liệu nội bộ không còn tham chiếu ngoài. |
| 4 | **Aggregation** (Tập hợp lỏng) | `o--` | `SimulationRunner o-- ISimulationObserver`; `SimulationRunner o-- IIntegrator`; `AbstractOdeIntegrator o-- IForceCalculator` | Đối tượng con được truyền vào qua `Constructor Injection` / `Subscribe()` — tồn tại độc lập bên ngoài, có thể hoán đổi hoặc hủy đăng ký tại runtime (`SetIntegrator`, `Unsubscribe`). |
| 5 | **Association** (Liên kết) | `-->` | `SimulationRunner --> SimulationModel`; `MainWindow --> SimulationConfig` | Đối tượng điều phối giữ tham chiếu tới mô hình đích để đọc/cập nhật trạng thái qua các phương thức được kiểm soát. |
| 6 | **Dependency** (Phụ thuộc tạm thời) | `..>` | `BarnesHutForceCalculator ..> OctreeNode`; `PlummerClusterGenerator ..> IRng`; `MainWindow ..> AddBodyDialog` | Chỉ sử dụng cục bộ trong thân hàm (tạo cây tạm theo từng bước tính lực hoặc mở hộp thoại theo sự kiện người dùng). |

---

## 3. Kiểm toán Số lượng Lớp Thực chất (Theo Khóa 1 — Rubric MI4090)

| Nhóm gói | Lớp / Struct / Interface thực chất | Số lượng |
| :--- | :--- | :---: |
| `NBodySim.Core/Domain` | `Vector3D`, `Mass`, `SofteningLength`, `BoundingBox3D`, `EnergySnapshot`, `OrbitalElements`, `CollisionEvent`, `BenchmarkResult`, `OctreeNode`, `CelestialBody`, `Star`, `Planet`, `SimulationConfig`, `SimulationModel` | **14** |
| `NBodySim.Core/Exceptions` | `NBodySimulationException`, `OutOfDomainParameterException`, `SingularConfigurationException`, `NumericalInstabilityException` | **4** |
| `NBodySim.Core/Interfaces` | `IIntegrator`, `IForceCalculator`, `ISimulationObserver`, `ISolverFactory`, `IPresetRepository`, `IRng`, `PresetDescriptor` | **7** |
| `NBodySim.Core/Integrators` | `AbstractOdeIntegrator`, `ExplicitEulerIntegrator`, `VelocityVerletIntegrator`, `Yoshida4Integrator`, `Rk4Integrator`, `Rkf45Integrator` | **6** |
| `NBodySim.Core/Forces` | `DirectSumForceCalculator`, `BarnesHutForceCalculator` | **2** |
| `NBodySim.Core/Patterns` + `Runner` | `DefaultSolverFactory`, `SimulationRunner`, `BenchmarkRunner` | **3** |
| `NBodySim.IO` | `JsonPresetRepository`, `CsvExporter`, `DeterministicRng`, `PlummerClusterGenerator` | **4** |
| `NBodySim.UI` | `MainWindow`, `PlotManager`, `WebView3DBridge`, `AddBodyDialog`, `EditBodyDialog` *(đã loại `App`, `AssemblyInfo` & DTO hiển thị `TelemetryDisplayRow`, `TelemetryRow`)* | **5** |
| **Tổng cộng thực chất** | **Vượt xa định mức `≥ 13` Domain/VO và `≥ 20` lớp UML tổng** | **45** |
