# 03. Kiến trúc Phân tầng (Package Architecture) & Phân tích Đánh đổi

## 1. Sơ đồ Gói 3 Tầng (Mermaid `flowchart TB`)

Chiều phụ thuộc đi **một chiều nghiêm ngặt vào tâm `NBodySim.Core`**, đảm bảo `0` phụ thuộc vòng (Circular Dependency) và `0` thư viện UI trong lõi.

```mermaid
flowchart TB
    subgraph UI["Tầng Hiển thị — NBodySim.UI (net10.0-windows)"]
        MW["MainWindow (WPF Shell / Observer)"]
        PM["PlotManager (ScottPlot 5)"]
        WB["WebView3DBridge (DTO JSON)"]
        DLG["AddBodyDialog / EditBodyDialog"]
        WEB["Assets/web (Three.js 3D Offline)"]
    end

    subgraph IO["Tầng Hạ tầng Dữ liệu — NBodySim.IO (net10.0)"]
        REPO["JsonPresetRepository"]
        CSV["CsvExporter (Observer)"]
        RNG["DeterministicRng"]
        PLUM["PlummerClusterGenerator"]
    end

    subgraph CORE["Tầng Lõi Thuần — NBodySim.Core (net10.0 • 0 UI)"]
        IF["Interfaces (6 HĐ + PresetDescriptor)"]
        DOM["Domain & Value Objects (14 kiểu)"]
        EXC["Exceptions (4 lớp)"]
        subgraph TV1["Phân hệ TV1"]
            INT["Integrators (Abstract + 5 ODE)"]
            PAT["Patterns (DefaultSolverFactory)"]
            RUN["Runner (SimulationRunner, BenchmarkRunner)"]
        end
        subgraph TV2["Phân hệ TV2"]
            FRC["Forces (DirectSum, BarnesHut)"]
        end
    end

    subgraph TEST["Tầng Kiểm thử Headless — NBodySim.Core.Tests (net10.0)"]
        UT["Unit Tests (36 ca)"]
        ST["Scientific Tests (17 ca)"]
        MK["Mocks / Stubs (5 lớp)"]
    end

    UI --> CORE
    UI --> IO
    WB -. JSON PostWebMessage .-> WEB
    IO --> CORE
    TV1 --> IF
    TV2 --> IF
    TV1 --> DOM
    TV2 --> DOM
    TEST --> CORE
    TEST --> IO
```

---

## 2. Kết quả Kiểm toán Ranh giới & Nguyên lý Kiến trúc

| Hạng mục kiểm toán | Kết quả thực tế | Bằng chứng |
| :--- | :---: | :--- |
| Target Framework của `NBodySim.Core` | `net10.0` thuần | `src/NBodySim.Core/NBodySim.Core.csproj` (không có `-windows`) |
| Số lệnh `using System.Windows / Microsoft.Web / ScottPlot` trong `Core` | **`0`** | Quét toàn bộ `src/NBodySim.Core/**/*.cs` |
| Phụ thuộc vòng (Circular Dependency) | **`0`** | `UI → IO → Core`, `UI → Core`, `Tests → IO/Core` |
| Khối `catch {}` rỗng trong toàn bộ `src/` | **`0`** | Đã loại bỏ hoàn toàn ở `MainWindow.xaml.cs` |
| Khả năng chạy Headless Test không mở UI | **Đạt 100%** | `dotnet test NBodySim.sln -c Release` → **`53/53 PASS`** |
| Ranh giới giao tiếp TV1 ↔ TV2 | **100% Interface** | `AbstractOdeIntegrator` chỉ giữ `IForceCalculator`, không gọi thẳng `BarnesHutForceCalculator` |

---

## 3. Phân tích Đánh đổi Kỹ thuật (Trade-offs — W)

### A. Đánh đổi giữa các thuật toán tính toán
| So sánh | Ưu điểm | Nhược điểm / Chi phí | Khi nào nên dùng |
| :--- | :--- | :--- | :--- |
| `ExplicitEuler` vs `VelocityVerlet` / `Yoshida4` | Euler cài đặt cực gọn, 1 lần tính lực/bước. | Euler không Symplectic → năng lượng trôi tuyến tính theo thời gian dài. | Euler chỉ để minh họa đối chứng; `VelocityVerlet`/`Yoshida4` cho mô phỏng quỹ đạo dài hạn bảo toàn cơ năng. |
| `RK4` vs `RKF45` | RK4 chi phí đều (4 lần tính lực/bước), rất chính xác cho quỹ đạo mượt. | `RKF45` phức tạp hơn (6 bậc + kiểm soát bước). | `RKF45` vượt trội cho sao chổi tâm sai cao ($e \approx 0.96$) cần tự động co bước quanh điểm cận nhật. |
| `DirectSum O(N²)` vs `BarnesHut O(N log N)` | `DirectSum` chính xác tuyệt đối, bảo toàn định luật Newton III ở mức sai số máy. | `BarnesHut` phát sinh chi phí dựng cây `OctreeNode` mỗi bước và sai số xấp xỉ tùy góc $\theta$. | `DirectSum` tối ưu khi $N \lesssim 100$ (như Hệ Mặt Trời 10 vật); `BarnesHut` vượt trội khi $N \ge 500\text{–}2500$ (cụm sao Plummer). |

### B. Đánh đổi của các GoF Design Patterns áp dụng
1. **Strategy (`IIntegrator`, `IForceCalculator`) + Factory Registry (`DefaultSolverFactory`):**
   - *Lợi ích:* Đổi nóng thuật toán ngay khi đang chạy và thêm bộ tích phân mới đạt **OCP** (0 sửa code cũ).
   - *Chi phí:* Tăng số lượng lớp và interface phải bảo trì; người mới đọc code phải đi qua tầng gián tiếp (`Factory` → `Interface` → `Concrete`) thay vì thấy ngay lời gọi trực tiếp.
2. **Template Method (`AbstractOdeIntegrator`):**
   - *Lợi ích:* Gom chốt chặn kiểm tra `dt > 0`, `ValidateFiniteState()`, `AdvanceTime()` về một chỗ (DRY).
   - *Chi phí:* Ràng buộc các lớp con vào đúng khung 4 bước; thuật toán có cách quản lý bước thời gian đặc biệt như `RKF45` phải tự chia nhỏ vòng lặp bước con bên trong `AdvanceCore()`.
3. **Observer (`ISimulationObserver`):**
   - *Lợi ích:* Tách hẳn `Core` khỏi `WPF` và `CsvExporter`.
   - *Chi phí:* Phải xử lý an toàn đa luồng (`lock (_syncLock)` + chụp mảng `snapshotObservers`) và điều phối cập nhật UI qua `Dispatcher.BeginInvoke` để tránh deadlock/treo giao diện.
