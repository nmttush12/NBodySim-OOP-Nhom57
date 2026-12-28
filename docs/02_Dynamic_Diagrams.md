# 02. Sơ đồ Hành vi Động (Sequence & Activity) — NBodySim_Nhom57_v2026

> Bao gồm **04 sơ đồ hành vi động** (02 Sequence + 02 Activity), bao phủ cả TV1 và TV2 cùng **luồng xuyên phân hệ TV1 ↔ TV2**, kèm hướng dẫn đặt Breakpoint kiểm chứng trực tiếp bằng IDE Debugger.

---

## 1. Sequence Diagram 1 — Vòng lặp Một Bước Mô phỏng Xuyên phân hệ (TV1 ↔ TV2)

```mermaid
sequenceDiagram
    autonumber
    actor User as Người dùng
    participant UI as MainWindow (UI / Observer)
    participant Runner as SimulationRunner (TV1)
    participant Int as AbstractOdeIntegrator (TV1)
    participant Force as BarnesHutForceCalculator (TV2)
    participant Tree as OctreeNode (TV2)
    participant Model as SimulationModel (Domain)
    participant Csv as CsvExporter (IO / Observer)

    User->>UI: Bấm Step / Chạy (RunAsync)
    UI->>Runner: StepOnce()
    Runner->>Int: Step(Model, dt)
    Note over Int: Template Method Pattern
    Int->>Int: Kiểm tra dt > 0 & IsFinite
    Int->>Int: AdvanceCore(Model, dt)
    Int->>Force: ComputeAccelerations(Bodies, eps, G)
    Force->>Tree: Xây dựng cây Octree 3D (BoundingBox3D)
    Tree-->>Force: TotalMass & CenterOfMass
    Force-->>Int: Vector3D[] accelerations
    Int->>Model: body.UpdateKinematics(newPos, newVel)
    Int->>Model: ValidateFiniteState() (chặn NaN/Inf)
    Int->>Model: AdvanceTime(dt)
    opt EnableCollisions == true
        Runner->>Model: ResolveCollisions()
        Model-->>Runner: IReadOnlyList<CollisionEvent>
    end
    Runner->>Model: ComputeSnapshot(elapsedMs)
    Model-->>Runner: EnergySnapshot
    Runner->>Csv: OnStepCompleted(Model, snap)
    Runner->>UI: OnStepCompleted(Model, snap)
    UI-->>User: Cập nhật cảnh 3D (WebView3DBridge) & đồ thị (PlotManager)
```

---

## 2. Sequence Diagram 2 — Hoán đổi Chiến lược Tích phân & Trường lực tại Runtime (TV1 — Strategy + Factory)

```mermaid
sequenceDiagram
    autonumber
    actor User as Người dùng
    participant UI as MainWindow
    participant Factory as DefaultSolverFactory (ISolverFactory)
    participant Force as IForceCalculator (DirectSum / BarnesHut)
    participant Int as IIntegrator (Verlet / Yoshida4 / RK4 / RKF45)
    participant Runner as SimulationRunner

    User->>UI: Chọn cặp Integrator / ForceCalculator mới
    UI->>Factory: CreateForceCalculator(config)
    Factory-->>UI: forceCalc (IForceCalculator)
    UI->>Factory: CreateIntegrator(config, forceCalc)
    Factory->>Int: Constructor Injection (forceCalc)
    Factory-->>UI: newIntegrator (IIntegrator)
    UI->>Runner: SetIntegrator(newIntegrator)
    Runner->>Int: ResetInternalState()
    Note over Runner,Int: Không khởi tạo lại SimulationModel — giữ nguyên trạng thái t, r, v
    Runner-->>UI: Sẵn sàng chạy tiếp bước kế
```

---

## 3. Activity Diagram 1 — Xây dựng & Duyệt Cây Octree 3D Barnes-Hut (TV2)

```mermaid
flowchart TD
    A(["Bắt đầu ComputeAccelerations(bodies, eps, G)"]) --> B["Tính BoundingBox3D bao trùm toàn bộ N thiên thể"]
    B --> C["Khởi tạo nút gốc OctreeNode(bounds)"]
    C --> D{"Còn thiên thể chưa chèn?"}
    D -- Có --> E["Insert(body): cập nhật TotalMass & CenterOfMass"]
    E --> F{"Nút là lá trống?"}
    F -- Có --> G["Gán body vào lá"]
    F -- Không --> H["Chia 8 octant con (CreateSubOctant) & đẩy vật cũ xuống"]
    H --> G
    G --> D
    D -- Hết --> I["Lưu LastOctreeBoxes phục vụ trực quan hóa 3D"]
    I --> J{"Duyệt từng thiên thể i = 0..N-1"}
    J -- Còn --> K{"Nút rỗng hoặc chứa chính i?"}
    K -- Có --> L["Bỏ qua nút"]
    K -- Không --> M{"Là nút lá HOẶC s / d < θ?"}
    M -- Có --> N["Cộng dồn gia tốc hấp dẫn mềm: a += G*M*dr / (d² + ε²)^(3/2)"]
    M -- Không --> O["Đệ quy xuống 8 nút con khác null"]
    N --> J
    O --> J
    L --> J
    J -- Xong --> P(["Trả mảng Vector3D[] accelerations"])
```

---

## 4. Activity Diagram 2 — Tích phân Bước Thích nghi RKF45 & Chốt Chặn An toàn Số (TV1)

```mermaid
flowchart TD
    A(["Bắt đầu AbstractOdeIntegrator.Step(model, dt)"]) --> B{"dt hữu hạn và > 0?"}
    B -- Sai --> E1["Ném OutOfDomainParameterException"]
    B -- Đúng --> C["Gọi AdvanceCore(model, dt) — RKF45"]
    C --> D["Khởi tạo remaining = dt, h = min(dt, gợi ý)"]
    D --> F{"remaining > 0?"}
    F -- Có --> G["Tính 6 bậc Runge-Kutta-Fehlberg (k1..k6)"]
    G --> H["Ước lượng sai số cục bộ err = ||y5 - y4||"]
    H --> I{"err <= tol hoặc h chạm hMin?"}
    I -- Đúng --> J["Chấp nhận bước: cập nhật r, v & remaining -= h"]
    I -- Sai --> K["Thu nhỏ bước h theo công thức an toàn (0.9 * (tol/err)^0.2)"]
    K --> G
    J --> L["Tăng/giảm h cho bước con kế tiếp"]
    L --> F
    F -- Hết --> M{"model.ValidateFiniteState() — 0 NaN/Inf?"}
    M -- Sai --> E2["Ném NumericalInstabilityException & OnFault()"]
    M -- Đúng --> N["model.AdvanceTime(dt)"]
    N --> Z(["Hoàn tất bước an toàn"])
```

---

## 5. Hướng dẫn Kiểm chứng bằng IDE Debugger (Đối chiếu A ↔ B)

| Phân hệ | Tệp & Dòng đặt Breakpoint | Điều kiện Breakpoint | Giá trị cần soi trên Watch & Call Stack |
| :--- | :--- | :--- | :--- |
| **TV1** | `AbstractOdeIntegrator.cs` → `Step()` | `model.StepCount == 5` | Call Stack: `MainWindow` → `SimulationRunner.StepOnce` → `AbstractOdeIntegrator.Step` → `AdvanceCore` (khớp Sequence 1). |
| **TV1** | `SimulationRunner.cs` → `SetIntegrator()` | *(không cần)* | Kiểm `_integrator` đổi kiểu runtime từ `VelocityVerletIntegrator` sang `Rk4Integrator` trong khi `Model.StepCount` giữ nguyên (khớp Sequence 2). |
| **TV2** | `BarnesHutForceCalculator.cs` → `ComputeAccelerations()` | `bodies.Count >= 10` | Watch `theta`, `LastOctreeBoxes.Count`, `acc[i].Norm()`, kiểm điều kiện `s / d < _theta` (khớp Activity 1). |
| **TV1↔TV2** | `SimulationRunner.cs` → `StepOnce()` | `model.StepCount == 10` | Soi `snap.RelativeDrift(Model.InitialTotalEnergy)` và xác nhận `CsvExporter` + `MainWindow` cùng nhận `OnStepCompleted`. |
