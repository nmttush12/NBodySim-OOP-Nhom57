# NBodySim_Nhom57_v2026 — Mô phỏng Hệ Cơ học Thiên thể (Bài toán N-vật thể)

**Học phần:** Lập trình hướng đối tượng (MI4090 – K69, Khoa Toán – Tin FAMI/SAMI, ĐHBK Hà Nội)  
**Nhóm 57:**
- **TV1 (Phân hệ 1 – ODE Integrators & Điều phối):** Nguyễn Mạnh Tiến (`202418994`)
- **TV2 (Phân hệ 2 – Force Field, Octree & IO/3D View):** Lê Nguyễn Hữu Nghĩa (`202418954`)

---

## 1. Kiến trúc Solution (3 Tầng Headless + Unit Test)

```text
NBodySim_Nhom57_v2026/
├── NBodySim.sln
├── src/
│   ├── NBodySim.Core/        # Pure .NET 10 Headless (0 UI, 0 WebView2, 0 ScottPlot)
│   ├── NBodySim.IO/          # Đọc/ghi JSON Config & Presets, Plummer Seed, Xuất CSV
│   └── NBodySim.UI/          # WPF Workbench + Services (PlotManager, WebView3DBridge) + 3D Three.js offline
├── tests/
│   └── NBodySim.Core.Tests/  # 53 Automated xUnit Test Cases (Headless)
└── data/
    ├── config.json
    └── presets/              # 6 kịch bản Preset chuẩn nạp 1-click (+ lưu preset tùy chỉnh)
```

---

## 2. Hướng dẫn Biên dịch & Chạy Sạch

### Yêu cầu môi trường
- **.NET 10 SDK** (`net10.0` / `net10.0-windows`)
- **Windows 10/11** có **Microsoft Edge WebView2 Runtime** (mặc định có sẵn trên Windows 10/11)

### Lệnh chạy từ thư mục gốc `NBodySim_Nhom57_v2026/`

1. **Khôi phục gói & biên dịch toàn Solution:**
   ```powershell
   dotnet restore NBodySim.sln
   dotnet build NBodySim.sln -c Release
   ```

2. **Chạy toàn bộ 53 Unit & Scientific Verification Test Cases (Headless):**
   ```powershell
   dotnet test NBodySim.sln -c Release --verbosity normal
   ```

3. **Khởi chạy ứng dụng giao diện 3D + Đồ thị Khoa học:**
   ```powershell
   dotnet run --project src/NBodySim.UI/NBodySim.UI.csproj -c Release
   ```

---

## 3. Tính năng nổi bật
- **7 Thuật toán tự cài đặt lõi (0 bọc thư viện):**
  - **TV1 (5 Bộ tích phân ODE):** `ExplicitEulerIntegrator` $O(h)$, `VelocityVerletIntegrator` $O(h^2)$ Symplectic, `Yoshida4Integrator` $O(h^4)$ Symplectic, `Rk4Integrator` $O(h^4)$, `Rkf45Integrator` $O(h^{4/5})$ thích nghi tự động.
  - **TV2 (2 Bộ tính trường lực):** `DirectSumForceCalculator` $O(N^2)$ đối xứng Newton III, `BarnesHutForceCalculator` $O(N\log N)$ Octree 3D.
- **Đồ họa 3D WebGL Offline (Three.js kiểu NASA's Eyes on the Solar System):**
  - Chiếu sáng đa nguồn sao ngày/đêm, độ nghiêng trục quay hành tinh thực tế, vành đai Sao Thổ 3D, Mặt Trăng quay quanh Trái Đất theo bán kính Hill, vành đai tiểu hành tinh `InstancedMesh`, đuôi sao chổi vật lý hướng ngược Mặt Trời, vết quỹ đạo mờ dần, và hiệu ứng sóng xung kích khi va chạm.
  - Góc nhìn nhanh (`3D` / `Top 2D` / `Side`), click chọn thiên thể để bám theo và xem tham số Kepler $(a, e, T)$ tức thời.
- **Sandbox, Va chạm & Kiểm chứng trực tiếp:**
  - **Body Inspector (`✏ Sửa/Xóa`)**, **Thêm thiên thể (`➕ Thêm`)**, **Lưu Preset (`💾 Lưu`)**, tùy chọn **Va chạm & Hợp nhất** bảo toàn động lượng, và **Đảo chiều thời gian (`⇄ Đảo chiều v`)**.
  - **4 Đồ thị ScottPlot 5:** Cơ năng $|\Delta E / E_0|$, Mô-men động lượng $|\Delta \mathbf{L}|$, Hội tụ Log-Log $O(h^p)$, Benchmark 4 cỡ $N=\{100, 500, 1500, 2500\}$.
  - **Phím tắt:** `Space` (Chạy/Tạm dừng), `→` (Step), `R` (Reset), `Esc` (Thoát Focus về toàn hệ).
  - Xuất đồng bộ **CSV + 4 ảnh đồ thị PNG + ảnh 3D PNG + JSON** vào thư mục `outputs/`.
