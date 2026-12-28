(function () {
  "use strict";

  const container = document.getElementById("canvas-container");
  const labelsLayer = document.getElementById("labels-layer");
  const hudSceneName = document.getElementById("hud-scene-name");
  const hudTime = document.getElementById("hud-time");
  const focusKindEl = document.getElementById("focus-kind");
  const focusNameEl = document.getElementById("focus-name");
  const fmDist = document.getElementById("fm-dist");
  const fmVel = document.getElementById("fm-vel");
  const fmSma = document.getElementById("fm-sma");
  const fmEcc = document.getElementById("fm-ecc");
  const fmPeriod = document.getElementById("fm-period");
  const fmMass = document.getElementById("fm-mass");
  const fmScale = document.getElementById("fm-scale");

  // --- Scene, Camera, Renderer ---
  const scene = new THREE.Scene();
  scene.background = new THREE.Color(0x02040A);

  const camera = new THREE.PerspectiveCamera(46, window.innerWidth / window.innerHeight, 0.01, 1200);
  const renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: "high-performance", preserveDrawingBuffer: true });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.setSize(window.innerWidth, window.innerHeight);
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 0.98;
  renderer.outputEncoding = THREE.sRGBEncoding;
  container.appendChild(renderer.domElement);
  const maxAniso = Math.min(8, renderer.capabilities.getMaxAnisotropy ? renderer.capabilities.getMaxAnisotropy() : 4);

  // --- Lighting (NASA Eyes Day/Night contrast + Multi-Star Support) ---
  const ambientLight = new THREE.AmbientLight(0xDCE4F2, 0.56);
  const hemiLight = new THREE.HemisphereLight(0xEEF2FF, 0x262D42, 0.34);
  scene.add(ambientLight, hemiLight);
  const starLights = [
    new THREE.PointLight(0xFFFDF6, 1.45, 0, 0.04),
    new THREE.PointLight(0xFFF6E5, 0, 0, 0.04),
    new THREE.PointLight(0xE0F2FE, 0, 0, 0.04),
  ];
  for (const sl of starLights) scene.add(sl);

  // --- Starfield + Subtle Deep-Space Milky Way Nebula Backdrop ---
  function createGalacticBackdrop() {
    const c = document.createElement("canvas");
    c.width = 512;
    c.height = 256;
    const ctx = c.getContext("2d");
    ctx.fillStyle = "#02040A";
    ctx.fillRect(0, 0, 512, 256);

    const band = ctx.createLinearGradient(0, 82, 0, 174);
    band.addColorStop(0.0, "rgba(15, 23, 42, 0.0)");
    band.addColorStop(0.35, "rgba(30, 58, 138, 0.16)");
    band.addColorStop(0.5, "rgba(99, 102, 241, 0.18)");
    band.addColorStop(0.65, "rgba(56, 189, 248, 0.12)");
    band.addColorStop(1.0, "rgba(15, 23, 42, 0.0)");
    ctx.fillStyle = band;
    ctx.fillRect(0, 72, 512, 112);

    let seed = 9001;
    const rnd = () => {
      seed = (seed * 16807) % 2147483647;
      return (seed - 1) / 2147483646;
    };
    for (let i = 0; i < 65; i++) {
      const x = rnd() * 512;
      const y = 96 + (rnd() - 0.5) * 58;
      const r = 14 + rnd() * 34;
      const rg = ctx.createRadialGradient(x, y, 1, x, y, r);
      rg.addColorStop(0, i % 2 === 0 ? "rgba(96, 165, 250, 0.09)" : "rgba(167, 139, 250, 0.08)");
      rg.addColorStop(1, "rgba(0,0,0,0)");
      ctx.fillStyle = rg;
      ctx.beginPath();
      ctx.arc(x, y, r, 0, Math.PI * 2);
      ctx.fill();
    }

    const skyTex = new THREE.CanvasTexture(c);
    skyTex.encoding = THREE.sRGBEncoding;
    const skyGeo = new THREE.SphereGeometry(620, 32, 20);
    const skyMat = new THREE.MeshBasicMaterial({ map: skyTex, side: THREE.BackSide, depthWrite: false });
    const skyMesh = new THREE.Mesh(skyGeo, skyMat);
    skyMesh.rotation.z = 0.42;
    scene.add(skyMesh);
  }
  createGalacticBackdrop();

  function createPointCircleTexture() {
    const c = document.createElement("canvas");
    c.width = 32;
    c.height = 32;
    const ctx = c.getContext("2d");
    const g = ctx.createRadialGradient(16, 16, 1, 16, 16, 15);
    g.addColorStop(0.0, "rgba(255, 255, 255, 1.0)");
    g.addColorStop(0.55, "rgba(255, 255, 255, 0.8)");
    g.addColorStop(1.0, "rgba(255, 255, 255, 0.0)");
    ctx.fillStyle = g;
    ctx.fillRect(0, 0, 32, 32);
    return new THREE.CanvasTexture(c);
  }
  const pointCircleTex = createPointCircleTexture();

  function createStarfield() {
    const count = 4200;
    const positions = new Float32Array(count * 3);
    const colors = new Float32Array(count * 3);
    const palette = [
      new THREE.Color(0xFFFFFF),
      new THREE.Color(0xCFE4FF),
      new THREE.Color(0xFFE7BA),
      new THREE.Color(0x9BB8FF),
    ];
    let seed = 1337;
    const rand = () => {
      seed = (seed * 16807) % 2147483647;
      return (seed - 1) / 2147483646;
    };

    for (let i = 0; i < count; i++) {
      const r = 240 + rand() * 350;
      const theta = rand() * Math.PI * 2;
      const phi = rand() < 0.48
        ? Math.PI / 2 + (rand() - 0.5) * 0.42
        : Math.acos(2 * rand() - 1);

      positions[i * 3] = r * Math.sin(phi) * Math.cos(theta);
      positions[i * 3 + 1] = r * Math.cos(phi);
      positions[i * 3 + 2] = r * Math.sin(phi) * Math.sin(theta);

      const c = palette[i % palette.length];
      const bright = 0.40 + rand() * 0.60;
      colors[i * 3] = c.r * bright;
      colors[i * 3 + 1] = c.g * bright;
      colors[i * 3 + 2] = c.b * bright;
    }

    const geo = new THREE.BufferGeometry();
    geo.setAttribute("position", new THREE.BufferAttribute(positions, 3));
    geo.setAttribute("color", new THREE.BufferAttribute(colors, 3));
    const mat = new THREE.PointsMaterial({ size: 1.45, map: pointCircleTex, alphaTest: 0.05, vertexColors: true, transparent: true, opacity: 0.92, sizeAttenuation: true, depthWrite: false });
    scene.add(new THREE.Points(geo, mat));
  }
  createStarfield();

  // --- Subtle ecliptic reference grid ---
  const eclipticGrid = new THREE.GridHelper(48, 24, 0x1E293B, 0x0F172A);
  eclipticGrid.position.y = -0.02;
  eclipticGrid.material.transparent = true;
  eclipticGrid.material.opacity = 0.35;
  eclipticGrid.visible = false;
  scene.add(eclipticGrid);

  // --- Seamless 3D Spherical Noise & Photorealistic PBR Planet Map Generator ---
  const PERM = new Uint8Array(512);
  (function initPerm() {
    const p = new Uint8Array(256);
    for (let i = 0; i < 256; i++) p[i] = i;
    let s = 20260409;
    for (let i = 255; i > 0; i--) {
      s = (s * 16807) % 2147483647;
      const j = s % (i + 1);
      const tmp = p[i];
      p[i] = p[j];
      p[j] = tmp;
    }
    for (let i = 0; i < 512; i++) PERM[i] = p[i & 255];
  })();

  function fade(t) { return t * t * t * (t * (t * 6 - 15) + 10); }
  function lerp(a, b, t) { return a + (b - a) * t; }

  function val3(ix, iy, iz) {
    const X = ix & 255, Y = iy & 255, Z = iz & 255;
    return PERM[PERM[PERM[X] + Y] + Z] / 255.0;
  }

  function noise3(x, y, z) {
    const fx = Math.floor(x), fy = Math.floor(y), fz = Math.floor(z);
    const tx = fade(x - fx), ty = fade(y - fy), tz = fade(z - fz);
    const x0 = fx, x1 = fx + 1, y0 = fy, y1 = fy + 1, z0 = fz, z1 = fz + 1;
    const c000 = val3(x0, y0, z0), c100 = val3(x1, y0, z0);
    const c010 = val3(x0, y1, z0), c110 = val3(x1, y1, z0);
    const c001 = val3(x0, y0, z1), c101 = val3(x1, y0, z1);
    const c011 = val3(x0, y1, z1), c111 = val3(x1, y1, z1);
    return lerp(
      lerp(lerp(c000, c100, tx), lerp(c010, c110, tx), ty),
      lerp(lerp(c001, c101, tx), lerp(c011, c111, tx), ty),
      tz
    );
  }

  function fbm3(x, y, z, octaves) {
    let sum = 0, amp = 0.5, norm = 0;
    for (let i = 0; i < octaves; i++) {
      sum += amp * noise3(x, y, z);
      norm += amp;
      x *= 2.04; y *= 2.04; z *= 2.04;
      amp *= 0.5;
    }
    return sum / norm;
  }

  function clamp255(v) { return v < 0 ? 0 : (v > 255 ? 255 : v | 0); }

  function makeDataTexture(data, w, h, isColor) {
    const tex = new THREE.DataTexture(data, w, h, THREE.RGBAFormat);
    tex.wrapS = THREE.RepeatWrapping;
    tex.wrapT = THREE.ClampToEdgeWrapping;
    tex.magFilter = THREE.LinearFilter;
    tex.minFilter = THREE.LinearMipmapLinearFilter;
    tex.generateMipmaps = true;
    tex.anisotropy = maxAniso;
    tex.flipY = true;
    if (isColor) tex.encoding = THREE.sRGBEncoding;
    tex.needsUpdate = true;
    return tex;
  }

  function buildCraters(seed, count) {
    const arr = [];
    let s = seed;
    const rnd = () => { s = (s * 16807) % 2147483647; return (s - 1) / 2147483646; };
    for (let i = 0; i < count; i++) {
      const phi = rnd() * Math.PI * 2;
      const cosT = 2 * rnd() - 1;
      const sinT = Math.sqrt(1 - cosT * cosT);
      arr.push({
        x: sinT * Math.cos(phi),
        y: cosT,
        z: sinT * Math.sin(phi),
        r: 0.035 + Math.pow(rnd(), 2.2) * 0.16,
        depth: 0.45 + rnd() * 0.55,
      });
    }
    return arr;
  }

  const planetMapsCache = new Map();
  const cachedAllTextures = new Set();

  function getPlanetMaps(key, fallbackHex) {
    const cacheKey = `${key}_${fallbackHex || ""}`;
    if (planetMapsCache.has(cacheKey)) return planetMapsCache.get(cacheKey);

    const W = 512, H = 256;
    const albedo = new Uint8Array(W * H * 4);
    const bump = (key === "earth" || key === "mars" || key === "mercury" || key === "moon") ? new Uint8Array(W * H * 4) : null;
    const rough = (key === "earth") ? new Uint8Array(W * H * 4) : null;
    const cloud = (key === "earth") ? new Uint8Array(W * H * 4) : null;
    const craters = (key === "moon") ? buildCraters(7711, 85) : (key === "mercury" ? buildCraters(3311, 110) : (key === "mars" ? buildCraters(5521, 55) : null));
    const baseCol = new THREE.Color(fallbackHex || "#94A3B8");

    for (let y = 0; y < H; y++) {
      const v = y / (H - 1);
      const theta = (1.0 - v) * Math.PI;
      const sinT = Math.sin(theta);
      const cosT = Math.cos(theta);
      const absLat = Math.abs(cosT);

      for (let x = 0; x < W; x++) {
        const u = x / W;
        const phi = u * Math.PI * 2;
        const sx = sinT * Math.cos(phi);
        const sy = cosT;
        const sz = sinT * Math.sin(phi);
        const idx = (y * W + x) * 4;

        let r = 128, g = 128, b = 128;
        let hVal = 128;
        let rVal = 200;

        if (key === "earth") {
          const cont = fbm3(sx * 2.1 + 1.4, sy * 2.1 - 0.8, sz * 2.1 + 0.5, 5);
          const detail = fbm3(sx * 7.5 + 3.1, sy * 7.5, sz * 7.5 - 1.9, 3);
          const elev = cont * 0.82 + detail * 0.18;
          const iceMask = absLat + (detail - 0.5) * 0.14;

          if (iceMask > 0.88) {
            r = 244; g = 249; b = 255; hVal = 165; rVal = 195;
          } else if (elev < 0.515) {
            const depth = Math.max(0, Math.min(1, (0.515 - elev) / 0.24));
            r = lerp(22, 6, depth);
            g = lerp(112, 34, depth);
            b = lerp(186, 106, depth);
            hVal = 95;
            rVal = 55; // Specular ocean glint!
          } else {
            const landH = Math.min(1, (elev - 0.515) / 0.30);
            const aridity = fbm3(sx * 3.4 - 4.0, sy * 3.4 + 2.2, sz * 3.4, 3);
            if (landH > 0.78) {
              r = lerp(138, 240, (landH - 0.78) / 0.22);
              g = lerp(128, 244, (landH - 0.78) / 0.22);
              b = lerp(118, 250, (landH - 0.78) / 0.22);
            } else if (aridity > 0.56 && absLat < 0.58) {
              r = lerp(182, 214, landH);
              g = lerp(156, 178, landH);
              b = lerp(98, 118, landH);
            } else {
              r = lerp(38, 92, landH);
              g = lerp(118, 134, landH);
              b = lerp(46, 56, landH);
            }
            hVal = clamp255(132 + landH * 115 + (detail - 0.5) * 35);
            rVal = 222;
          }

          // Separate dynamic cloud layer
          const w1 = fbm3(sx * 3.1 + 5.2, sy * 2.8, sz * 3.1 - 3.4, 3);
          const cw = fbm3(sx * 4.8 + w1 * 1.6, sy * 5.6 - w1 * 1.2, sz * 4.8 + w1 * 1.4, 4);
          const cAlpha = cw > 0.53 ? Math.min(242, ((cw - 0.53) / 0.24) * 242) : 0;
          cloud[idx] = 248; cloud[idx + 1] = 251; cloud[idx + 2] = 255; cloud[idx + 3] = clamp255(cAlpha);
        } else if (key === "jupiter") {
          const warp = fbm3(sx * 3.6 + 1.2, sy * 4.4, sz * 3.6 - 0.8, 4);
          const fine = fbm3(sx * 9.0 + warp * 2.2, sy * 14.0, sz * 9.0, 3);
          const lat = sy + (warp - 0.5) * 0.20 + (fine - 0.5) * 0.05;
          const bands = Math.sin(lat * 26.0) * 0.5 + Math.cos(lat * 11.5) * 0.35 + (fine - 0.5) * 0.3;
          const t = Math.max(0, Math.min(1, 0.5 + bands * 0.48));
          const polarBlend = Math.max(0, Math.min(1, (absLat - 0.58) / 0.34));
          r = lerp(lerp(138, 246, t), 118, polarBlend * 0.55);
          g = lerp(lerp(82, 226, t), 132, polarBlend * 0.55);
          b = lerp(lerp(52, 196, t), 148, polarBlend * 0.55);
          if (absLat > 0.72) {
            const pDark = (absLat - 0.72) / 0.28;
            r = lerp(r, 110, pDark * 0.55);
            g = lerp(g, 92, pDark * 0.55);
            b = lerp(b, 82, pDark * 0.55);
          }
          // Great Red Spot near southern tropical belt
          const dxS = (u - 0.62) * 3.2, dyS = (sy + 0.34) * 6.8;
          const spotD = dxS * dxS + dyS * dyS;
          if (spotD < 1.0) {
            const k = (1.0 - spotD) * (0.7 + fine * 0.3);
            r = lerp(r, 198, k);
            g = lerp(g, 74, k);
            b = lerp(b, 48, k);
          }
        } else if (key === "saturn") {
          const warp = fbm3(sx * 3.0, sy * 5.0 + 2.1, sz * 3.0, 3);
          const lat = sy + (warp - 0.5) * 0.07;
          const bands = Math.sin(lat * 22.0) * 0.45 + Math.cos(lat * 9.0) * 0.35;
          const t = Math.max(0, Math.min(1, 0.52 + bands * 0.42));
          r = lerp(194, 245, t);
          g = lerp(164, 224, t);
          b = lerp(112, 166, t);
          if (absLat > 0.76) {
            const pD = (absLat - 0.76) / 0.24;
            r = lerp(r, 140, pD * 0.45);
            g = lerp(g, 134, pD * 0.45);
            b = lerp(b, 118, pD * 0.45);
          }
        } else if (key === "mars") {
          const rock = fbm3(sx * 2.8 + 0.5, sy * 2.8, sz * 2.8 - 1.3, 5);
          const fine = fbm3(sx * 9.5, sy * 9.5, sz * 9.5, 3);
          let cMod = 0;
          if (craters) {
            for (let ci = 0; ci < craters.length; ci++) {
              const cr = craters[ci];
              const d = Math.hypot(sx - cr.x, sy - cr.y, sz - cr.z) / cr.r;
              if (d < 1.18) {
                if (d < 0.82) cMod -= (1.0 - d / 0.82) * cr.depth * 0.35;
                else cMod += (1.0 - Math.abs(d - 0.96) / 0.22) * cr.depth * 0.25;
              }
            }
          }
          if (absLat > 0.90 + (fine - 0.5) * 0.06) {
            r = 242; g = 240; b = 238; hVal = 175;
          } else {
            const t = Math.max(0, Math.min(1, rock * 0.75 + fine * 0.25));
            r = lerp(136, 224, t) + cMod * 35;
            g = lerp(56, 118, t) + cMod * 25;
            b = lerp(34, 68, t) + cMod * 20;
            hVal = clamp255(115 + t * 90 + cMod * 90);
          }
        } else if (key === "venus") {
          const w = fbm3(sx * 2.6 + 4.1, sy * 3.2, sz * 2.6, 4);
          const chev = fbm3(sx * 4.4 + w * 1.9, sy * 8.5, sz * 4.4 - w * 1.5, 4);
          const t = Math.max(0, Math.min(1, chev * 0.75 + Math.sin(sy * 12 + w * 4) * 0.14 + 0.1));
          r = lerp(188, 248, t);
          g = lerp(132, 212, t);
          b = lerp(56, 134, t);
        } else if (key === "uranus") {
          const haze = fbm3(sx * 2.5, sy * 5.0, sz * 2.5, 3);
          const bnd = Math.sin(sy * 10.0) * 0.15 + haze * 0.25;
          const t = Math.max(0, Math.min(1, 0.55 + bnd));
          r = lerp(96, 168, t);
          g = lerp(208, 242, t);
          b = lerp(224, 248, t);
        } else if (key === "neptune") {
          const w = fbm3(sx * 3.4, sy * 6.0, sz * 3.4, 4);
          const bands = Math.sin(sy * 18.0 + w * 2.5) * 0.35 + (w - 0.5) * 0.4;
          const t = Math.max(0, Math.min(1, 0.5 + bands * 0.5));
          r = lerp(28, 86, t);
          g = lerp(66, 154, t);
          b = lerp(178, 248, t);
          // Bright high-altitude methane cirrus streak
          if (w > 0.68 && absLat < 0.6) {
            const st = (w - 0.68) / 0.18;
            r = lerp(r, 210, st); g = lerp(g, 234, st); b = lerp(b, 255, st);
          }
        } else if (key === "mercury" || key === "moon") {
          const baseFbm = fbm3(sx * 3.2 + 2.1, sy * 3.2, sz * 3.2, 4);
          const fine = fbm3(sx * 11.0, sy * 11.0, sz * 11.0, 3);
          let lum = (key === "moon" ? 168 : 138) + (baseFbm - 0.5) * 52 + (fine - 0.5) * 28;
          let hOff = (baseFbm - 0.5) * 45 + (fine - 0.5) * 25;
          if (key === "moon") {
            const maria = fbm3(sx * 1.9 - 1.4, sy * 1.9 + 0.7, sz * 1.9, 4);
            if (maria < 0.47) {
              const mk = Math.min(1, (0.47 - maria) / 0.16);
              lum = lerp(lum, 92, mk * 0.75);
              hOff -= mk * 24;
            }
          }
          if (craters) {
            for (let ci = 0; ci < craters.length; ci++) {
              const cr = craters[ci];
              const d = Math.hypot(sx - cr.x, sy - cr.y, sz - cr.z) / cr.r;
              if (d < 1.24) {
                if (d < 0.80) {
                  const k = (1.0 - d / 0.80) * cr.depth;
                  lum -= k * 42;
                  hOff -= k * 75;
                } else {
                  const k = Math.max(0, 1.0 - Math.abs(d - 0.96) / 0.25) * cr.depth;
                  lum += k * 34;
                  hOff += k * 45;
                }
              }
            }
          }
          r = lum * 1.01; g = lum; b = lum * 0.99;
          hVal = clamp255(128 + hOff);
        } else {
          const rock = fbm3(sx * 4.0 + 1.0, sy * 4.0, sz * 4.0, 4);
          const k = 0.72 + rock * 0.56;
          r = baseCol.r * 255 * k;
          g = baseCol.g * 255 * k;
          b = baseCol.b * 255 * k;
        }

        albedo[idx] = clamp255(r);
        albedo[idx + 1] = clamp255(g);
        albedo[idx + 2] = clamp255(b);
        albedo[idx + 3] = 255;

        if (bump) { bump[idx] = hVal; bump[idx + 1] = hVal; bump[idx + 2] = hVal; bump[idx + 3] = 255; }
        if (rough) { rough[idx] = rVal; rough[idx + 1] = rVal; rough[idx + 2] = rVal; rough[idx + 3] = 255; }
      }
    }

    const bundle = {
      map: makeDataTexture(albedo, W, H, true),
      bumpMap: bump ? makeDataTexture(bump, W, H, false) : null,
      roughnessMap: rough ? makeDataTexture(rough, W, H, false) : null,
      cloudMap: cloud ? makeDataTexture(cloud, W, H, true) : null,
    };
    planetMapsCache.set(cacheKey, bundle);
    cachedAllTextures.add(bundle.map);
    if (bundle.bumpMap) cachedAllTextures.add(bundle.bumpMap);
    if (bundle.roughnessMap) cachedAllTextures.add(bundle.roughnessMap);
    if (bundle.cloudMap) cachedAllTextures.add(bundle.cloudMap);
    return bundle;
  }

  function createGlowTexture() {
    const c = document.createElement("canvas");
    c.width = 256;
    c.height = 256;
    const ctx = c.getContext("2d");
    const grad = ctx.createRadialGradient(128, 128, 4, 128, 128, 128);
    grad.addColorStop(0.0, "rgba(255, 255, 244, 1.0)");
    grad.addColorStop(0.14, "rgba(254, 240, 138, 0.94)");
    grad.addColorStop(0.32, "rgba(251, 146, 60, 0.52)");
    grad.addColorStop(0.58, "rgba(234, 88, 12, 0.16)");
    grad.addColorStop(0.82, "rgba(194, 65, 12, 0.04)");
    grad.addColorStop(1.0, "rgba(194, 65, 12, 0.0)");
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, 256, 256);
    const tex = new THREE.CanvasTexture(c);
    tex.encoding = THREE.sRGBEncoding;
    return tex;
  }
  const sunGlowTex = createGlowTexture();

  function createSaturnRingTexture() {
    const c = document.createElement("canvas");
    c.width = 512;
    c.height = 32;
    const ctx = c.getContext("2d");
    for (let x = 0; x < 512; x++) {
      const u = x / 511;
      let alpha = 0;
      let col = "#FDE68A";
      if (u < 0.06 || u > 0.98) {
        alpha = 0;
      } else if (u < 0.22) {
        // C Ring (dusky translucent inner ring)
        alpha = 0.20 + 0.08 * Math.sin(u * 140);
        col = "#A89373";
      } else if (u < 0.56) {
        // B Ring (bright dense icy bands)
        alpha = 0.72 + 0.22 * Math.sin(u * 190) + 0.06 * Math.cos(u * 380);
        col = "#FEF3C7";
      } else if (u < 0.635) {
        // Cassini Division (dark gap)
        alpha = 0.06;
        col = "#473B2A";
      } else if (u < 0.89 || u > 0.915) {
        // A Ring + Encke Gap
        alpha = (u > 0.89 && u <= 0.915) ? 0.08 : (0.50 + 0.16 * Math.sin(u * 210));
        col = "#E7D5A9";
      }
      ctx.fillStyle = col;
      ctx.globalAlpha = Math.max(0, Math.min(1, alpha));
      ctx.fillRect(x, 0, 1, 32);
    }
    const tex = new THREE.CanvasTexture(c);
    tex.encoding = THREE.sRGBEncoding;
    return tex;
  }
  const ringTex = createSaturnRingTexture();

  function createUranusRingTexture() {
    const c = document.createElement("canvas");
    c.width = 256;
    c.height = 16;
    const ctx = c.getContext("2d");
    const grad = ctx.createLinearGradient(0, 0, 256, 0);
    grad.addColorStop(0.0, "rgba(165, 243, 252, 0.0)");
    grad.addColorStop(0.32, "rgba(165, 243, 252, 0.35)");
    grad.addColorStop(0.44, "rgba(165, 243, 252, 0.06)");
    grad.addColorStop(0.76, "rgba(207, 250, 254, 0.45)");
    grad.addColorStop(1.0, "rgba(165, 243, 252, 0.0)");
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, 256, 16);
    const tex = new THREE.CanvasTexture(c);
    tex.encoding = THREE.sRGBEncoding;
    return tex;
  }
  const uranusRingTex = createUranusRingTexture();

  // --- GLSL Animated Sun Plasma Shader & Fresnel Atmosphere Shader ---
  const sunMaterials = [];
  function createSunMaterial(colorHex) {
    const mat = new THREE.ShaderMaterial({
      uniforms: {
        uTime: { value: 0 },
        uBaseColor: { value: new THREE.Color(colorHex || "#FDB813") },
      },
      vertexShader: `
        varying vec3 vPos;
        varying vec3 vNorm;
        varying vec3 vView;
        void main() {
          vPos = normalize(position);
          vec4 mv = modelViewMatrix * vec4(position, 1.0);
          vNorm = normalize(normalMatrix * normal);
          vView = -mv.xyz;
          gl_Position = projectionMatrix * mv;
        }
      `,
      fragmentShader: `
        uniform float uTime;
        uniform vec3 uBaseColor;
        varying vec3 vPos;
        varying vec3 vNorm;
        varying vec3 vView;

        float hash(vec3 p) {
          p = fract(p * 0.3183099 + 0.1);
          p *= 17.0;
          return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
        }
        float noise(vec3 x) {
          vec3 i = floor(x);
          vec3 f = fract(x);
          f = f * f * (3.0 - 2.0 * f);
          return mix(
            mix(mix(hash(i + vec3(0,0,0)), hash(i + vec3(1,0,0)), f.x),
                mix(hash(i + vec3(0,1,0)), hash(i + vec3(1,1,0)), f.x), f.y),
            mix(mix(hash(i + vec3(0,0,1)), hash(i + vec3(1,0,1)), f.x),
                mix(hash(i + vec3(0,1,1)), hash(i + vec3(1,1,1)), f.x), f.y),
            f.z
          );
        }
        float fbm(vec3 p) {
          float v = 0.0;
          float a = 0.5;
          for (int i = 0; i < 4; i++) {
            v += a * noise(p);
            p = p * 2.15 + vec3(0.17, 0.31, 0.23);
            a *= 0.5;
          }
          return v;
        }
        void main() {
          vec3 p = vPos * 5.2 + vec3(uTime * 0.14, -uTime * 0.10, uTime * 0.09);
          float q = fbm(p);
          float gran = fbm(vPos * 10.5 + vec3(q * 1.4, -uTime * 0.22, uTime * 0.16));
          float ndv = clamp(dot(normalize(vNorm), normalize(vView)), 0.0, 1.0);
          float limb = pow(ndv, 0.45);
          vec3 hotCore = mix(vec3(1.0, 0.42, 0.05), uBaseColor * 1.15, gran);
          hotCore = mix(hotCore, vec3(1.0, 0.97, 0.80), smoothstep(0.56, 0.85, gran) * limb);
          vec3 col = hotCore * (0.72 + 0.55 * limb);
          gl_FragColor = vec4(col, 1.0);
        }
      `,
    });
    sunMaterials.push(mat);
    return mat;
  }

  const ATMO_COLORS = {
    earth: [0x38BDF8, 0.95],
    venus: [0xFCD34D, 0.65],
    mars: [0xFB923C, 0.38],
    jupiter: [0xFDBA74, 0.40],
    saturn: [0xFDE68A, 0.35],
    uranus: [0x67E8F9, 0.55],
    neptune: [0x60A5FA, 0.62],
  };

  function createAtmosphereMesh(radius, hexColor, strength) {
    const geo = new THREE.SphereGeometry(radius * 1.018, 48, 32);
    const mat = new THREE.ShaderMaterial({
      uniforms: {
        uColor: { value: new THREE.Color(hexColor) },
        uStrength: { value: strength },
      },
      vertexShader: `
        varying vec3 vNormal;
        varying vec3 vView;
        void main() {
          vec4 mv = modelViewMatrix * vec4(position, 1.0);
          vNormal = normalize(normalMatrix * normal);
          vView = -mv.xyz;
          gl_Position = projectionMatrix * mv;
        }
      `,
      fragmentShader: `
        uniform vec3 uColor;
        uniform float uStrength;
        varying vec3 vNormal;
        varying vec3 vView;
        void main() {
          float rim = pow(1.0 - clamp(dot(normalize(vNormal), normalize(vView)), 0.0, 1.0), 3.1);
          gl_FragColor = vec4(uColor, rim * uStrength * 0.58);
        }
      `,
      transparent: true,
      blending: THREE.AdditiveBlending,
      side: THREE.FrontSide,
      depthWrite: false,
    });
    return new THREE.Mesh(geo, mat);
  }

  // --- Coordinate Mapping (Simulation (X,Y,Z) -> Three.js (X, Z, -Y) with optional NASA Log Scale) ---
  let state = {
    useLogScale: true,
    showTrails: true,
    showOrbitGuides: false,
    showLabels: true,
    showVelocity: false,
    showOctree: false,
    showAsteroidBelt: true,
    focusedId: null,
    bodies: [],
    isLargeCluster: false,
    lastFrameData: null,
  };

  const AXIAL_TILTS = {
    mercury: 0.001,
    venus: 3.096,
    earth: 0.409,
    moon: 0.117,
    mars: 0.440,
    jupiter: 0.055,
    saturn: 0.466,
    uranus: 1.707,
    neptune: 0.494,
  };

  function mapPosition(pos) {
    const x = pos[0], y = pos[1], z = pos[2];
    const r = Math.sqrt(x * x + y * y + z * z);
    if (!state.useLogScale || r < 1e-9 || state.isLargeCluster) {
      // Three.js Y-up: map simulation Z -> Three.Y, simulation Y -> -Three.Z
      return new THREE.Vector3(x, z, -y);
    }
    // NASA Eyes style log radial compression so Mercury (0.39 AU) and Neptune (30 AU) both look great
    const scaledR = 4.6 * Math.log(1.0 + 1.65 * r);
    const factor = scaledR / r;
    return new THREE.Vector3(x * factor, z * factor, -y * factor);
  }

  function findBodyInList(allBodies, id) {
    if (!id || !allBodies) return null;
    for (let i = 0; i < allBodies.length; i++) {
      if (allBodies[i].id === id) return allBodies[i];
    }
    return null;
  }

  function getVisualScaleFactor(allBodies) {
    if (state.useLogScale || state.isLargeCluster || !allBodies || allBodies.length === 0) {
      return 1.0;
    }
    const star0 = allBodies.find((x) => x.kind === "Star");
    const origin = star0 ? star0.pos : [0, 0, 0];
    const maxStarR = star0 ? Math.max(0.55, star0.radius || 0.76) : 0.55;
    let minDist = Infinity;
    for (let i = 0; i < allBodies.length; i++) {
      const b = allBodies[i];
      if (star0 && b.id === star0.id) continue;
      const parentId = b.orbital && b.orbital.parentId;
      if (parentId) {
        const parent = findBodyInList(allBodies, parentId);
        if (parent && parent.kind !== "Star") continue;
      }
      const d = Math.hypot(b.pos[0] - origin[0], b.pos[1] - origin[1], b.pos[2] - origin[2]);
      if (d > 1e-4 && d < minDist) minDist = d;
    }
    if (!Number.isFinite(minDist)) return 1.0;
    return Math.min(1.0, Math.max(0.18, (minDist * 0.42) / maxStarR));
  }

  function applyBodyVisualScales() {
    if (state.isLargeCluster) return;
    const f = getVisualScaleFactor(state.bodies);
    for (const vis of bodyVisuals.values()) {
      vis.pivot.scale.setScalar(f);
    }
  }

  function getDisplayPosition(body, allBodies) {
    if (state.isLargeCluster) {
      return mapPosition(body.pos);
    }
    const parentId = body.orbital && body.orbital.parentId;
    if (parentId) {
      const parent = findBodyInList(allBodies, parentId);
      if (parent && parent.kind !== "Star") {
        const parentWorld = mapPosition(parent.pos);
        const rx = body.pos[0] - parent.pos[0];
        const ry = body.pos[2] - parent.pos[2];
        const rz = -(body.pos[1] - parent.pos[1]);
        const rRel = Math.hypot(rx, ry, rz);
        if (rRel > 1e-9) {
          const scaleFactor = getVisualScaleFactor(allBodies);
          const parentVisR = Math.max(0.11, parent.radius || 0.155) * scaleFactor;
          const refA = body.orbital && Number.isFinite(body.orbital.a) && body.orbital.a > 0 ? body.orbital.a : 0.0025695;
          const visualOffset = parentVisR * 3.35 * Math.min(3.5, Math.max(0.5, rRel / refA));
          const inv = visualOffset / rRel;
          return new THREE.Vector3(parentWorld.x + rx * inv, parentWorld.y + ry * inv, parentWorld.z + rz * inv);
        }
      }
    }
    return mapPosition(body.pos);
  }

  // --- Dynamic Scene Groups ---
  const bodiesGroup = new THREE.Group();
  const orbitGuidesGroup = new THREE.Group();
  const trailsGroup = new THREE.Group();
  const vectorsGroup = new THREE.Group();
  const octreeGroup = new THREE.Group();
  const asteroidGroup = new THREE.Group();
  const effectsGroup = new THREE.Group();
  scene.add(bodiesGroup, orbitGuidesGroup, trailsGroup, vectorsGroup, octreeGroup, asteroidGroup, effectsGroup);

  let bodyVisuals = new Map(); // id -> { pivot, mesh, trailPositions, trailColors, baseColor, trailCount, maxTrails, trailLine, velArrow, tailMesh, labelEl, meta }
  let clusterPointsMesh = null;
  const activeFlashes = [];

  // --- Custom Smooth Orbit Camera Controller ---
  const camCtrl = {
    target: new THREE.Vector3(0, 0, 0),
    desiredTarget: new THREE.Vector3(0, 0, 0),
    yaw: 0.65,
    desiredYaw: 0.65,
    pitch: 0.58,
    desiredPitch: 0.58,
    distance: 22.0,
    desiredDistance: 22.0,
    isDragging: false,
    lastX: 0,
    lastY: 0,
  };

  function updateCameraPosition() {
    camCtrl.target.lerp(camCtrl.desiredTarget, 0.14);
    camCtrl.distance += (camCtrl.desiredDistance - camCtrl.distance) * 0.14;
    if (!camCtrl.isDragging) {
      camCtrl.yaw += (camCtrl.desiredYaw - camCtrl.yaw) * 0.14;
      camCtrl.pitch += (camCtrl.desiredPitch - camCtrl.pitch) * 0.14;
    }

    const cp = Math.cos(camCtrl.pitch);
    const sp = Math.sin(camCtrl.pitch);
    const cy = Math.cos(camCtrl.yaw);
    const sy = Math.sin(camCtrl.yaw);

    camera.position.set(
      camCtrl.target.x + camCtrl.distance * cp * sy,
      camCtrl.target.y + camCtrl.distance * sp,
      camCtrl.target.z + camCtrl.distance * cp * cy
    );
    camera.lookAt(camCtrl.target);
  }

  function setCameraView(mode) {
    if (mode === "top") {
      camCtrl.desiredPitch = 1.53;
    } else if (mode === "side") {
      camCtrl.desiredPitch = 0.03;
    } else {
      camCtrl.desiredYaw = 0.65;
      camCtrl.desiredPitch = 0.58;
    }
  }

  // Mouse & Raycaster Interaction
  const raycaster = new THREE.Raycaster();
  const pointer = new THREE.Vector2();
  let downPos = { x: 0, y: 0 };

  renderer.domElement.addEventListener("pointerdown", (e) => {
    camCtrl.isDragging = true;
    camCtrl.lastX = e.clientX;
    camCtrl.lastY = e.clientY;
    downPos = { x: e.clientX, y: e.clientY };
  });

  window.addEventListener("pointermove", (e) => {
    if (!camCtrl.isDragging) return;
    const dx = e.clientX - camCtrl.lastX;
    const dy = e.clientY - camCtrl.lastY;
    camCtrl.lastX = e.clientX;
    camCtrl.lastY = e.clientY;
    camCtrl.yaw -= dx * 0.0065;
    camCtrl.pitch = Math.max(-1.54, Math.min(1.54, camCtrl.pitch + dy * 0.0065));
    camCtrl.desiredYaw = camCtrl.yaw;
    camCtrl.desiredPitch = camCtrl.pitch;
  });

  window.addEventListener("pointerup", (e) => {
    const moved = Math.hypot(e.clientX - downPos.x, e.clientY - downPos.y);
    camCtrl.isDragging = false;
    if (moved < 5 && !state.isLargeCluster) {
      pointer.x = (e.clientX / window.innerWidth) * 2 - 1;
      pointer.y = -(e.clientY / window.innerHeight) * 2 + 1;
      raycaster.setFromCamera(pointer, camera);
      const meshes = Array.from(bodyVisuals.values()).map((v) => v.mesh);
      const hits = raycaster.intersectObjects(meshes, false);
      if (hits.length > 0 && hits[0].object.userData.bodyId) {
        focusBody(hits[0].object.userData.bodyId);
      }
    }
  });

  renderer.domElement.addEventListener("wheel", (e) => {
    e.preventDefault();
    const factor = e.deltaY > 0 ? 1.12 : 0.89;
    camCtrl.desiredDistance = Math.max(0.12, Math.min(180, camCtrl.desiredDistance * factor));
  }, { passive: false });

  window.addEventListener("resize", () => {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
  });

  // --- Dispose & Clear Scene ---
  const sharedTextures = new Set([sunGlowTex, ringTex, uranusRingTex, pointCircleTex]);
  function isProtectedTexture(tex) {
    return !tex || sharedTextures.has(tex) || cachedAllTextures.has(tex);
  }

  function disposeObject3D(obj) {
    if (!obj) return;
    if (obj.geometry) obj.geometry.dispose();
    if (obj.material) {
      const mats = Array.isArray(obj.material) ? obj.material : [obj.material];
      for (const m of mats) {
        if (m && m.map && !isProtectedTexture(m.map)) {
          m.map.dispose();
        }
        if (m && typeof m.dispose === "function") m.dispose();
      }
    }
    if (obj.children && obj.children.length > 0) {
      for (const ch of obj.children) disposeObject3D(ch);
    }
  }

  let octreeLineSegments = null;
  const octreeLineMat = new THREE.LineBasicMaterial({ color: 0x14B8A6, transparent: true, opacity: 0.30 });

  function clearGroup(group) {
    while (group.children.length) {
      const ch = group.children[0];
      group.remove(ch);
      disposeObject3D(ch);
    }
  }

  function clearSceneObjects() {
    sunMaterials.length = 0;
    clearGroup(bodiesGroup);
    clearGroup(orbitGuidesGroup);
    clearGroup(trailsGroup);
    clearGroup(vectorsGroup);
    clearGroup(octreeGroup);
    clearGroup(asteroidGroup);
    octreeLineSegments = null;
    labelsLayer.innerHTML = "";
    bodyVisuals.clear();
    clusterPointsMesh = null;
  }

  function isCometBody(b) {
    if (!b || b.kind === "Star") return false;
    if (/comet|chổi|halley/i.test(b.name || "") || /comet|halley/i.test(b.id || "")) return true;
    return Boolean(b.orbital && Number.isFinite(b.orbital.e) && b.orbital.e >= 0.70);
  }

  function buildAsteroidBelt(bodies) {
    clearGroup(asteroidGroup);
    if (!state.showAsteroidBelt || state.isLargeCluster || !bodies) return;
    const hasMars = Boolean(findBodyInList(bodies, "mars"));
    const hasJupiter = Boolean(findBodyInList(bodies, "jupiter"));
    if (!hasMars || !hasJupiter) return;

    const count = 2200;
    const posArr = new Float32Array(count * 3);
    const colArr = new Float32Array(count * 3);
    const palette = [
      new THREE.Color(0xCBD5E1),
      new THREE.Color(0x94A3B8),
      new THREE.Color(0xD6C3A5),
      new THREE.Color(0x64748B),
    ];
    let seed = 424242;
    const rand = () => {
      seed = (seed * 16807) % 2147483647;
      return (seed - 1) / 2147483646;
    };

    for (let i = 0; i < count; i++) {
      const rAu = 2.10 + rand() * 1.25;
      const phi = rand() * Math.PI * 2;
      const zAu = (rand() - 0.5) * 0.22;
      const pos = mapPosition([rAu * Math.cos(phi), rAu * Math.sin(phi), zAu]);
      posArr[i * 3] = pos.x;
      posArr[i * 3 + 1] = pos.y;
      posArr[i * 3 + 2] = pos.z;

      const baseCol = palette[i % palette.length];
      const shade = 0.65 + rand() * 0.45;
      colArr[i * 3] = baseCol.r * shade;
      colArr[i * 3 + 1] = baseCol.g * shade;
      colArr[i * 3 + 2] = baseCol.b * shade;
    }

    const geo = new THREE.BufferGeometry();
    geo.setAttribute("position", new THREE.BufferAttribute(posArr, 3));
    geo.setAttribute("color", new THREE.BufferAttribute(colArr, 3));
    const mat = new THREE.PointsMaterial({
      size: 0.068,
      map: pointCircleTex,
      alphaTest: 0.05,
      vertexColors: true,
      transparent: true,
      opacity: 0.78,
      sizeAttenuation: true,
      depthWrite: false,
    });
    asteroidGroup.add(new THREE.Points(geo, mat));
  }

  function buildOrbitGuides(bodies) {
    clearGroup(orbitGuidesGroup);
    if (state.isLargeCluster || !bodies || bodies.length === 0) return;

    const star0 = bodies.find((x) => x.kind === "Star");
    if (!star0) return;
    const muStar = 39.4784176 * Math.max(0.01, star0.mass || 1.0);

    for (const b of bodies) {
      const vis = bodyVisuals.get(b.id);
      if (vis) vis.satRing = null;
      if (b.kind === "Star" || isCometBody(b)) continue;

      const orb = b.orbital;
      const parent = orb && orb.parentId ? findBodyInList(bodies, orb.parentId) : null;
      const isSat = Boolean(parent && parent.kind !== "Star");

      if (isSat && vis) {
        const parentVis = bodyVisuals.get(parent.id);
        const scaleFactor = getVisualScaleFactor(bodies);
        const parentVisR = Math.max(0.11, parent.radius || 0.155) * scaleFactor;
        const ringR = parentVisR * 3.35;
        const rx = b.pos[0] - parent.pos[0];
        const ry = b.pos[1] - parent.pos[1];
        const rz = b.pos[2] - parent.pos[2];
        const vx = b.vel ? (b.vel[0] - (parent.vel ? parent.vel[0] : 0)) : 0;
        const vy = b.vel ? (b.vel[1] - (parent.vel ? parent.vel[1] : 0)) : 0;
        const vz = b.vel ? (b.vel[2] - (parent.vel ? parent.vel[2] : 0)) : 0;

        let ux = rx, uy = ry, uz = rz;
        const uLen = Math.hypot(ux, uy, uz);
        if (uLen > 1e-8) {
          ux /= uLen; uy /= uLen; uz /= uLen;
        } else {
          ux = 1; uy = 0; uz = 0;
        }
        let hx = uy * vz - uz * vy;
        let hy = uz * vx - ux * vz;
        let hz = ux * vy - uy * vx;
        let hLen = Math.hypot(hx, hy, hz);
        if (hLen < 1e-8) {
          hx = 0; hy = -Math.sin(0.0897); hz = Math.cos(0.0897);
          hLen = 1;
        }
        hx /= hLen; hy /= hLen; hz /= hLen;
        const wx = hy * uz - hz * uy;
        const wy = hz * ux - hx * uz;
        const wz = hx * uy - hy * ux;

        const pts = [];
        const segs = 128;
        for (let s = 0; s < segs; s++) {
          const ang = (s / segs) * Math.PI * 2;
          const ca = Math.cos(ang), sa = Math.sin(ang);
          const ox = (ux * ca + wx * sa) * ringR;
          const oy = (uy * ca + wy * sa) * ringR;
          const oz = (uz * ca + wz * sa) * ringR;
          pts.push(new THREE.Vector3(ox, oz, -oy));
        }
        const geo = new THREE.BufferGeometry().setFromPoints(pts);
        const mat = new THREE.LineBasicMaterial({ color: 0x94A3B8, transparent: true, opacity: 0.55 });
        const satRing = new THREE.LineLoop(geo, mat);
        satRing.position.copy(parentVis ? parentVis.pivot.position : getDisplayPosition(parent, bodies));
        satRing.frustumCulled = false;
        orbitGuidesGroup.add(satRing);
        vis.satRing = satRing;
        continue;
      }

      const rx = b.pos[0] - star0.pos[0];
      const ry = b.pos[1] - star0.pos[1];
      const rz = b.pos[2] - star0.pos[2];
      const rNow = Math.hypot(rx, ry, rz);
      if (rNow < 1e-5) continue;

      const u = new THREE.Vector3(rx / rNow, ry / rNow, rz / rNow);
      const vx = b.vel ? (b.vel[0] - (star0.vel ? star0.vel[0] : 0)) : 0;
      const vy = b.vel ? (b.vel[1] - (star0.vel ? star0.vel[1] : 0)) : 0;
      const vz = b.vel ? (b.vel[2] - (star0.vel ? star0.vel[2] : 0)) : 0;
      const vVec = new THREE.Vector3(vx, vy, vz);
      const hVec = new THREE.Vector3().crossVectors(new THREE.Vector3(rx, ry, rz), vVec);
      if (hVec.length() < 1e-7) hVec.set(0, 0, 1);
      hVec.normalize();
      const w = new THREE.Vector3().crossVectors(hVec, u).normalize();

      const hMag = new THREE.Vector3(rx, ry, rz).cross(vVec).length();
      const pLatus = (hMag * hMag) / muStar;
      const eVec = new THREE.Vector3().crossVectors(vVec, new THREE.Vector3(rx, ry, rz).cross(vVec)).divideScalar(muStar).sub(u);
      const ecc = eVec.length();
      const useKepler = Number.isFinite(ecc) && ecc < 0.72 && Number.isFinite(pLatus) && pLatus > 1e-4;
      let pAxis = u, qAxis = w;
      if (useKepler && ecc > 1e-4) {
        pAxis = eVec.clone().normalize();
        qAxis = new THREE.Vector3().crossVectors(hVec, pAxis).normalize();
      }

      const pts = [];
      const segs = 180;
      for (let s = 0; s < segs; s++) {
        const nu = (s / segs) * Math.PI * 2;
        const rOrb = useKepler ? (pLatus / (1.0 + ecc * Math.cos(nu))) : rNow;
        const ca = Math.cos(nu), sa = Math.sin(nu);
        const px = star0.pos[0] + (pAxis.x * ca + qAxis.x * sa) * rOrb;
        const py = star0.pos[1] + (pAxis.y * ca + qAxis.y * sa) * rOrb;
        const pz = star0.pos[2] + (pAxis.z * ca + qAxis.z * sa) * rOrb;
        pts.push(mapPosition([px, py, pz]));
      }
      const geo = new THREE.BufferGeometry().setFromPoints(pts);
      const guideMat = new THREE.LineBasicMaterial({
        color: new THREE.Color(b.color || "#94A3B8"),
        transparent: true,
        opacity: 0.40,
      });
      const ring = new THREE.LineLoop(geo, guideMat);
      ring.frustumCulled = false;
      orbitGuidesGroup.add(ring);
    }
    orbitGuidesGroup.visible = state.showOrbitGuides && !state.isLargeCluster;
  }

  function spawnCollisionFlashes(collisions) {
    if (!collisions || collisions.length === 0) return;
    for (const c of collisions) {
      const worldPos = mapPosition(c.position);
      const ringGeo = new THREE.RingGeometry(0.08, 0.22, 32);
      const ringMat = new THREE.MeshBasicMaterial({
        color: 0xFBBF24,
        side: THREE.DoubleSide,
        transparent: true,
        opacity: 0.95,
        blending: THREE.AdditiveBlending,
      });
      const ring = new THREE.Mesh(ringGeo, ringMat);
      ring.position.copy(worldPos);
      ring.rotation.x = Math.PI / 2;
      effectsGroup.add(ring);
      activeFlashes.push({ mesh: ring, birth: performance.now(), duration: 900 });
    }
  }

  function initBodies(bodies, sceneName) {
    clearSceneObjects();
    state.bodies = bodies || [];
    state.isLargeCluster = state.bodies.length > 25;
    hudSceneName.textContent = (sceneName || "NBODYSIM 3D").toUpperCase();

    if (state.isLargeCluster) {
      // High-performance GPU Points for N > 25 clusters (300 - 2000 bodies)
      const count = state.bodies.length;
      const posArr = new Float32Array(count * 3);
      const colArr = new Float32Array(count * 3);
      for (let i = 0; i < count; i++) {
        const b = state.bodies[i];
        const v = mapPosition(b.pos);
        posArr[i * 3] = v.x;
        posArr[i * 3 + 1] = v.y;
        posArr[i * 3 + 2] = v.z;
        const c = new THREE.Color(b.color || "#93C5FD");
        colArr[i * 3] = c.r;
        colArr[i * 3 + 1] = c.g;
        colArr[i * 3 + 2] = c.b;
      }
      const geo = new THREE.BufferGeometry();
      geo.setAttribute("position", new THREE.BufferAttribute(posArr, 3));
      geo.setAttribute("color", new THREE.BufferAttribute(colArr, 3));
      const mat = new THREE.PointsMaterial({ size: 0.24, vertexColors: true, transparent: true, opacity: 0.92 });
      clusterPointsMesh = new THREE.Points(geo, mat);
      bodiesGroup.add(clusterPointsMesh);

      // Add glowing central star sprite
      const star0 = state.bodies[0];
      if (star0) {
        const spMat = new THREE.SpriteMaterial({ map: sunGlowTex, color: 0xFDB813, blending: THREE.AdditiveBlending });
        const sp = new THREE.Sprite(spMat);
        sp.scale.set(2.4, 2.4, 1);
        sp.position.copy(mapPosition(star0.pos));
        bodiesGroup.add(sp);
      }

      camCtrl.desiredDistance = 26;
      focusBody(null);
      return;
    }

    // Rich 3D Planetary Meshes (NASA Eyes style)
    const maxTrails = 360;
    let starIdx = 0;
    for (const sl of starLights) sl.intensity = 0;

    for (const b of state.bodies) {
      const isStar = b.kind === "Star";
      const radius = isStar ? Math.max(0.55, b.radius || 0.76) : Math.max(0.042, b.radius || 0.15);
      const texKey = isStar ? "sun" : (b.texture || "rocky");
      const geo = new THREE.SphereGeometry(radius, 64, 48);
      let mat;
      let maps = null;
      if (isStar) {
        mat = createSunMaterial(b.color);
      } else {
        maps = getPlanetMaps(texKey, b.color);
        const stdOpts = {
          map: maps.map,
          roughness: texKey === "venus" ? 0.85 : 0.88,
          metalness: 0.0,
        };
        if (maps.bumpMap) {
          stdOpts.bumpMap = maps.bumpMap;
          stdOpts.bumpScale = texKey === "earth" ? 0.014 : 0.022;
        }
        if (maps.roughnessMap) {
          stdOpts.roughnessMap = maps.roughnessMap;
          stdOpts.roughness = 0.95;
        }
        mat = new THREE.MeshStandardMaterial(stdOpts);
      }

      const pivot = new THREE.Group();
      const worldPos = getDisplayPosition(b, state.bodies);
      pivot.position.copy(worldPos);
      pivot.rotation.z = AXIAL_TILTS[texKey] || 0;
      bodiesGroup.add(pivot);

      const mesh = new THREE.Mesh(geo, mat);
      mesh.userData.bodyId = b.id;
      pivot.add(mesh);

      let cloudMesh = null;
      if (maps && maps.cloudMap) {
        const cloudGeo = new THREE.SphereGeometry(radius * 1.014, 48, 32);
        const cloudMat = new THREE.MeshStandardMaterial({
          map: maps.cloudMap,
          transparent: true,
          opacity: 0.72,
          roughness: 0.9,
          depthWrite: false,
        });
        cloudMesh = new THREE.Mesh(cloudGeo, cloudMat);
        pivot.add(cloudMesh);
      }

      if (isStar) {
        const innerMat = new THREE.SpriteMaterial({
          map: sunGlowTex,
          color: new THREE.Color(b.color || "#FFF3B0"),
          transparent: true,
          opacity: 0.95,
          blending: THREE.AdditiveBlending,
          depthWrite: false,
        });
        const innerGlow = new THREE.Sprite(innerMat);
        innerGlow.scale.set(radius * 3.8, radius * 3.8, 1);
        pivot.add(innerGlow);

        const outerMat = new THREE.SpriteMaterial({
          map: sunGlowTex,
          color: new THREE.Color("#F97316"),
          transparent: true,
          opacity: 0.72,
          blending: THREE.AdditiveBlending,
          depthWrite: false,
        });
        const outerGlow = new THREE.Sprite(outerMat);
        outerGlow.scale.set(radius * 9.5, radius * 9.5, 1);
        pivot.add(outerGlow);

        if (starIdx < starLights.length) {
          const lightColor = new THREE.Color(0xFFFDF6).lerp(new THREE.Color(b.color || "#FFFDF6"), 0.14);
          starLights[starIdx].position.copy(worldPos);
          starLights[starIdx].color.copy(lightColor);
          starLights[starIdx].intensity = starIdx === 0 ? 1.45 : 0.95;
          starIdx++;
        }
      }

      if (b.hasRings) {
        const isUranus = texKey === "uranus";
        const rInner = radius * (isUranus ? 1.55 : 1.38);
        const rOuter = radius * (isUranus ? 2.15 : 2.65);
        const ringGeo = new THREE.RingGeometry(rInner, rOuter, 96);
        const posAttr = ringGeo.attributes.position;
        const uvAttr = ringGeo.attributes.uv;
        for (let idx = 0; idx < posAttr.count; idx++) {
          const vx = posAttr.getX(idx);
          const vy = posAttr.getY(idx);
          const dist = Math.sqrt(vx * vx + vy * vy);
          const u = (dist - rInner) / (rOuter - rInner);
          uvAttr.setXY(idx, u, 0.5);
        }
        const ringMat = new THREE.MeshStandardMaterial({
          map: isUranus ? uranusRingTex : ringTex,
          side: THREE.DoubleSide,
          transparent: true,
          opacity: isUranus ? 0.58 : 0.92,
          roughness: 0.88,
          metalness: 0.0,
        });
        const ringMesh = new THREE.Mesh(ringGeo, ringMat);
        ringMesh.rotation.x = Math.PI / 2;
        pivot.add(ringMesh);
      }

      // Fresnel Atmospheric Rim Shader
      if (!isStar && ATMO_COLORS[texKey]) {
        const [aCol, aStrength] = ATMO_COLORS[texKey];
        pivot.add(createAtmosphereMesh(radius, aCol, aStrength));
      }

      // Comet physical tail pointing away from primary Star
      let tailMesh = null;
      if (isCometBody(b)) {
        const tailGeo = new THREE.ConeGeometry(radius * 0.85, 1.0, 14, 1, true);
        tailGeo.translate(0, 0.5, 0);
        const tailMat = new THREE.MeshBasicMaterial({
          color: 0x7DD3FC,
          transparent: true,
          opacity: 0.42,
          blending: THREE.AdditiveBlending,
          side: THREE.DoubleSide,
          depthWrite: false,
        });
        tailMesh = new THREE.Mesh(tailGeo, tailMat);
        tailMesh.position.copy(worldPos);
        bodiesGroup.add(tailMesh);
      }

      // Gradient Fading Orbit Trail Line
      const baseColor = new THREE.Color(b.color || "#94A3B8");
      const trailPositions = new Float32Array(maxTrails * 3);
      const trailColors = new Float32Array(maxTrails * 3);
      const trailGeo = new THREE.BufferGeometry();
      trailGeo.setAttribute("position", new THREE.BufferAttribute(trailPositions, 3));
      trailGeo.setAttribute("color", new THREE.BufferAttribute(trailColors, 3));
      trailGeo.setDrawRange(0, 0);
      const trailMat = new THREE.LineBasicMaterial({
        vertexColors: true,
        transparent: true,
        opacity: isStar ? 0.35 : 0.85,
      });
      const trailLine = new THREE.Line(trailGeo, trailMat);
      trailLine.frustumCulled = false;
      trailsGroup.add(trailLine);

      // Velocity Vector Arrow
      const velArrow = new THREE.ArrowHelper(new THREE.Vector3(1, 0, 0), worldPos, 1.0, 0x38BDF8, 0.22, 0.11);
      velArrow.visible = state.showVelocity;
      vectorsGroup.add(velArrow);

      // Floating Label
      const labelEl = document.createElement("div");
      labelEl.className = "planet-label";
      labelEl.textContent = b.name;
      labelEl.addEventListener("click", (ev) => {
        ev.stopPropagation();
        focusBody(b.id);
      });
      labelsLayer.appendChild(labelEl);

      bodyVisuals.set(b.id, {
        pivot,
        mesh,
        cloudMesh,
        trailPositions,
        trailColors,
        baseColor,
        trailCount: 0,
        maxTrails,
        trailLine,
        satRing: null,
        velArrow,
        tailMesh,
        labelEl,
        meta: b,
      });
    }

    applyBodyVisualScales();
    buildOrbitGuides(state.bodies);
    buildAsteroidBelt(state.bodies);
    camCtrl.desiredDistance = state.bodies.length > 5 ? 25.5 : 12;
    focusBody(state.focusedId);
  }

  function updateOctreeBoxes(boxes) {
    if (octreeLineSegments) {
      octreeGroup.remove(octreeLineSegments);
      octreeLineSegments.geometry.dispose();
      octreeLineSegments = null;
    }
    if (!state.showOctree || !boxes || boxes.length === 0) return;

    // Gộp toàn bộ lưới Octree vào 1 BufferGeometry duy nhất + ánh xạ đúng Log/True scale (0 VRAM leak)
    const edgesIdx = [
      0, 1, 1, 3, 3, 2, 2, 0,
      4, 5, 5, 7, 7, 6, 6, 4,
      0, 4, 1, 5, 2, 6, 3, 7,
    ];
    const verts = new Float32Array(boxes.length * 24 * 3);
    let ptr = 0;

    for (let bi = 0; bi < boxes.length; bi++) {
      const box = boxes[bi];
      const cx = box.center[0], cy = box.center[1], cz = box.center[2], h = box.half;
      const corners = [
        mapPosition([cx - h, cy - h, cz - h]),
        mapPosition([cx + h, cy - h, cz - h]),
        mapPosition([cx - h, cy + h, cz - h]),
        mapPosition([cx + h, cy + h, cz - h]),
        mapPosition([cx - h, cy - h, cz + h]),
        mapPosition([cx + h, cy - h, cz + h]),
        mapPosition([cx - h, cy + h, cz + h]),
        mapPosition([cx + h, cy + h, cz + h]),
      ];
      for (let ei = 0; ei < 24; ei++) {
        const p = corners[edgesIdx[ei]];
        verts[ptr++] = p.x;
        verts[ptr++] = p.y;
        verts[ptr++] = p.z;
      }
    }

    const geo = new THREE.BufferGeometry();
    geo.setAttribute("position", new THREE.BufferAttribute(verts, 3));
    octreeLineSegments = new THREE.LineSegments(geo, octreeLineMat);
    octreeGroup.add(octreeLineSegments);
  }

  function applyBodyPositions(bodies, step, time, octree) {
    hudTime.textContent = `t = ${(time || 0).toFixed(3)} yr | Step k = ${step || 0} | N = ${bodies.length} | ${fpsCounter.fps} FPS`;

    if (state.isLargeCluster && clusterPointsMesh) {
      const posAttr = clusterPointsMesh.geometry.attributes.position;
      for (let i = 0; i < bodies.length; i++) {
        const v = mapPosition(bodies[i].pos);
        posAttr.setXYZ(i, v.x, v.y, v.z);
      }
      posAttr.needsUpdate = true;
      updateOctreeBoxes(octree);
      return;
    }

    let starIdx = 0;
    const primaryStarPos = starLights[0].position;
    const upVec = new THREE.Vector3(0, 1, 0);

    for (const b of bodies) {
      const vis = bodyVisuals.get(b.id);
      if (!vis) continue;
      vis.meta = b;

      const worldPos = getDisplayPosition(b, bodies);
      vis.pivot.position.copy(worldPos);
      vis.mesh.rotation.y += 0.012;
      if (vis.cloudMesh) vis.cloudMesh.rotation.y += 0.016;

      if (b.kind === "Star" && starIdx < starLights.length) {
        starLights[starIdx].position.copy(worldPos);
        starIdx++;
      }

      if (vis.tailMesh) {
        const away = worldPos.clone().sub(primaryStarPos);
        const dWorld = away.length();
        const rAu = Math.max(0.15, Math.hypot(b.pos[0], b.pos[1], b.pos[2]));
        if (dWorld > 1e-4) {
          vis.tailMesh.visible = true;
          vis.tailMesh.position.copy(worldPos);
          vis.tailMesh.quaternion.setFromUnitVectors(upVec, away.normalize());
          const tailLen = Math.min(3.2, Math.max(0.35, 1.4 / Math.pow(rAu, 0.75)));
          vis.tailMesh.scale.set(1, tailLen, 1);
          vis.tailMesh.material.opacity = Math.min(0.62, Math.max(0.12, 0.35 / rAu));
        } else {
          vis.tailMesh.visible = false;
        }
      }

      // Append trail point if moved enough
      const tp = vis.trailPositions;
      const tc = vis.trailColors;
      let shouldAppend = vis.trailCount === 0;
      if (!shouldAppend) {
        const lastIdx = (vis.trailCount - 1) * 3;
        const d = Math.hypot(worldPos.x - tp[lastIdx], worldPos.y - tp[lastIdx + 1], worldPos.z - tp[lastIdx + 2]);
        if (d > 0.04) shouldAppend = true;
      }

      if (shouldAppend) {
        if (vis.trailCount < vis.maxTrails) {
          const off = vis.trailCount * 3;
          tp[off] = worldPos.x;
          tp[off + 1] = worldPos.y;
          tp[off + 2] = worldPos.z;
          vis.trailCount++;
        } else {
          tp.copyWithin(0, 3);
          const off = (vis.maxTrails - 1) * 3;
          tp[off] = worldPos.x;
          tp[off + 1] = worldPos.y;
          tp[off + 2] = worldPos.z;
        }
        const denom = Math.max(1, vis.trailCount - 1);
        for (let ti = 0; ti < vis.trailCount; ti++) {
          const fade = 0.06 + 0.94 * (ti / denom);
          const cOff = ti * 3;
          tc[cOff] = vis.baseColor.r * fade;
          tc[cOff + 1] = vis.baseColor.g * fade;
          tc[cOff + 2] = vis.baseColor.b * fade;
        }
        vis.trailLine.geometry.attributes.position.needsUpdate = true;
        vis.trailLine.geometry.attributes.color.needsUpdate = true;
        vis.trailLine.geometry.setDrawRange(0, vis.trailCount);
      }
      if (vis.satRing) {
        const orb = b.orbital;
        const parent = orb && orb.parentId ? findBodyInList(bodies, orb.parentId) : null;
        const parentVis = parent ? bodyVisuals.get(parent.id) : null;
        if (parentVis) vis.satRing.position.copy(parentVis.pivot.position);
      }
      vis.trailLine.visible = state.showTrails;

      // Velocity vector
      vis.velArrow.visible = state.showVelocity && b.vel;
      if (vis.velArrow.visible) {
        const vDir = new THREE.Vector3(b.vel[0], b.vel[2], -b.vel[1]);
        const vLen = vDir.length();
        if (vLen > 1e-8) {
          vis.velArrow.position.copy(worldPos);
          vis.velArrow.setDirection(vDir.normalize());
          vis.velArrow.setLength(Math.min(2.6, 0.35 + vLen * 0.14), 0.22, 0.1);
        }
      }
    }

    updateOctreeBoxes(octree);
    updateFocusHud();
  }

  function updateFrame(payload) {
    if (!payload) return;
    state.lastFrameData = payload;

    const bodies = payload.bodies || [];
    if (bodies.length !== state.bodies.length || (bodies.length > 0 && !state.isLargeCluster && !bodyVisuals.has(bodies[0].id))) {
      initBodies(bodies, payload.sceneName);
    }

    state.bodies = bodies;
    applyBodyPositions(bodies, payload.step, payload.time, payload.octree);
    if (payload.collisions) spawnCollisionFlashes(payload.collisions);
  }

  function updatePositions(payload) {
    if (!payload || !state.bodies || state.bodies.length === 0) return;
    const positions = payload.positions || [];
    const velocities = payload.velocities || [];
    const orbitals = payload.orbitals || [];
    const n = Math.min(state.bodies.length, positions.length);

    for (let i = 0; i < n; i++) {
      state.bodies[i].pos = positions[i];
      if (velocities[i]) state.bodies[i].vel = velocities[i];
      state.bodies[i].orbital = orbitals[i] || null;
    }

    state.lastFrameData = {
      step: payload.step,
      time: payload.time,
      sceneName: state.lastFrameData ? state.lastFrameData.sceneName : "NBODYSIM 3D",
      bodies: state.bodies,
      octree: payload.octree,
    };

    applyBodyPositions(state.bodies, payload.step, payload.time, payload.octree);
    if (payload.collisions) spawnCollisionFlashes(payload.collisions);
  }

  function focusBody(id) {
    state.focusedId = id || null;
    for (const [bid, vis] of bodyVisuals.entries()) {
      vis.labelEl.classList.toggle("focused", bid === state.focusedId);
    }
    if (state.focusedId && bodyVisuals.has(state.focusedId)) {
      const vis = bodyVisuals.get(state.focusedId);
      camCtrl.desiredTarget.copy(vis.pivot.position);
      const baseR = vis.mesh.geometry.parameters.radius || 0.2;
      const r = baseR * (vis.pivot.scale ? vis.pivot.scale.x : 1.0);
      const hasSat = state.bodies.some((x) => x.orbital && x.orbital.parentId === state.focusedId);
      camCtrl.desiredDistance = Math.max(0.18, hasSat ? r * 10.5 : r * 6.8);
    } else {
      camCtrl.desiredTarget.set(0, 0, 0);
      camCtrl.desiredDistance = state.bodies.length > 5 ? 25.5 : 11;
    }
    updateFocusHud();
  }

  function updateFocusHud() {
    fmScale.textContent = state.useLogScale && !state.isLargeCluster ? "NASA Log Scale" : "True Scale (AU)";
    if (!state.focusedId || !bodyVisuals.has(state.focusedId)) {
      focusKindEl.textContent = "TOÀN HỆ • FREE CAMERA";
      focusNameEl.textContent = state.bodies.length > 25 ? `Cụm thiên hà (${state.bodies.length} vật)` : "Toàn hệ Thiên thể";
      fmDist.textContent = "—";
      fmVel.textContent = "—";
      fmSma.textContent = "—";
      fmEcc.textContent = "—";
      fmPeriod.textContent = "—";
      fmMass.textContent = "—";
      return;
    }

    const b = bodyVisuals.get(state.focusedId).meta;
    const orb = b.orbital;
    const parent = orb && orb.parentId ? findBodyInList(state.bodies, orb.parentId) : null;
    const isSatellite = Boolean(parent && parent.kind !== "Star");

    const r = isSatellite && Number.isFinite(orb.relDist)
      ? orb.relDist
      : Math.hypot(b.pos[0], b.pos[1], b.pos[2]);
    const v = isSatellite && Number.isFinite(orb.relVel)
      ? orb.relVel
      : (b.vel ? Math.hypot(b.vel[0], b.vel[1], b.vel[2]) : 0);
    const kms = v * 4.7405; // 1 AU/yr ≈ 4.7405 km/s

    focusKindEl.textContent = (isSatellite ? `SATELLITE (${parent.name})` : (b.kind || "Planet")).toUpperCase() + " • FOCUS LOCK";
    focusNameEl.textContent = b.name;
    if (isSatellite || r < 0.05) {
      const km = Math.round(r * 149597870.7).toLocaleString("en-US");
      fmDist.textContent = `${km} km (${r.toFixed(5)} AU)`;
    } else {
      fmDist.textContent = `${r.toFixed(4)} AU`;
    }
    fmVel.textContent = `${v.toFixed(3)} AU/yr (${kms.toFixed(2)} km/s)`;

    if (orb) {
      const a = orb.a;
      const e = orb.e;
      const t = orb.period;
      if (Number.isFinite(a) && a > 0) {
        fmSma.textContent = a < 0.05
          ? `${Math.round(a * 149597870.7).toLocaleString("en-US")} km`
          : `${a.toFixed(3)} AU`;
      } else {
        fmSma.textContent = "Hyperbolic (∞)";
      }
      fmEcc.textContent = Number.isFinite(e) ? e.toFixed(4) : "—";
      if (Number.isFinite(t) && t > 0) {
        fmPeriod.textContent = t < 0.25 ? `${(t * 365.25).toFixed(1)} ngày` : `${t.toFixed(3)} yr`;
      } else {
        fmPeriod.textContent = "Không khép kín";
      }
    } else {
      fmSma.textContent = "Tâm hấp dẫn";
      fmEcc.textContent = "—";
      fmPeriod.textContent = "—";
    }
    fmMass.textContent = `${Number(b.mass).toExponential(3)} M☉`;
  }

  function updateLabels() {
    if (state.isLargeCluster) return;
    const width = window.innerWidth;
    const height = window.innerHeight;
    const camUp = new THREE.Vector3(0, 1, 0).applyQuaternion(camera.quaternion);
    const anchor = new THREE.Vector3();
    for (const vis of bodyVisuals.values()) {
      if (!state.showLabels) {
        vis.labelEl.style.display = "none";
        continue;
      }
      const baseR = (vis.mesh && vis.mesh.geometry && vis.mesh.geometry.parameters && vis.mesh.geometry.parameters.radius) || 0.15;
      const rVis = baseR * (vis.pivot.scale ? vis.pivot.scale.x : 1.0);
      anchor.copy(vis.pivot.position).addScaledVector(camUp, rVis);
      const p = anchor.project(camera);
      if (p.z > 1.0 || p.z < -1.0) {
        vis.labelEl.style.display = "none";
      } else {
        vis.labelEl.style.display = "block";
        vis.labelEl.style.left = `${(p.x * 0.5 + 0.5) * width}px`;
        vis.labelEl.style.top = `${(-p.y * 0.5 + 0.5) * height}px`;
      }
    }
  }

  function resetTrails() {
    for (const vis of bodyVisuals.values()) {
      vis.trailCount = 0;
      vis.trailLine.geometry.setDrawRange(0, 0);
    }
  }

  function setOptions(opts) {
    if (!opts) return;
    const scaleChanged = typeof opts.useLogScale === "boolean" && opts.useLogScale !== state.useLogScale;
    if (typeof opts.useLogScale === "boolean") state.useLogScale = opts.useLogScale;
    if (typeof opts.showTrails === "boolean") state.showTrails = opts.showTrails;
    if (typeof opts.showOrbitGuides === "boolean") state.showOrbitGuides = opts.showOrbitGuides;
    orbitGuidesGroup.visible = state.showOrbitGuides && !state.isLargeCluster;
    if (typeof opts.showLabels === "boolean") state.showLabels = opts.showLabels;
    if (typeof opts.showVelocity === "boolean") state.showVelocity = opts.showVelocity;
    if (typeof opts.showOctree === "boolean") {
      state.showOctree = opts.showOctree;
      if (!state.showOctree) updateOctreeBoxes([]);
    }
    if (typeof opts.showAsteroidBelt === "boolean") {
      state.showAsteroidBelt = opts.showAsteroidBelt;
      buildAsteroidBelt(state.bodies);
    }
    if (scaleChanged) {
      applyBodyVisualScales();
      resetTrails();
      buildOrbitGuides(state.bodies);
      buildAsteroidBelt(state.bodies);
      if (state.lastFrameData) updateFrame(state.lastFrameData);
      if (state.focusedId) focusBody(state.focusedId);
    } else if (state.lastFrameData) {
      updateFrame(state.lastFrameData);
    }
    updateFocusHud();
  }

  // --- Animation Loop ---
  const fpsCounter = { frames: 0, lastTs: performance.now(), fps: 60 };
  function animate() {
    requestAnimationFrame(animate);
    fpsCounter.frames++;
    const now = performance.now();
    if (now - fpsCounter.lastTs >= 1000) {
      fpsCounter.fps = fpsCounter.frames;
      fpsCounter.frames = 0;
      fpsCounter.lastTs = now;
    }

    asteroidGroup.rotation.y += 0.0007;

    const uTime = now * 0.001;
    for (let i = 0; i < sunMaterials.length; i++) {
      sunMaterials[i].uniforms.uTime.value = uTime;
    }
    if (!state.isLargeCluster) {
      for (const vis of bodyVisuals.values()) {
        vis.mesh.rotation.y += 0.003;
        if (vis.cloudMesh) vis.cloudMesh.rotation.y += 0.0042;
      }
    }

    for (let i = activeFlashes.length - 1; i >= 0; i--) {
      const f = activeFlashes[i];
      const elapsed = now - f.birth;
      if (elapsed >= f.duration) {
        effectsGroup.remove(f.mesh);
        disposeObject3D(f.mesh);
        activeFlashes.splice(i, 1);
      } else {
        const t = elapsed / f.duration;
        const sc = 1.0 + t * 5.5;
        f.mesh.scale.set(sc, sc, sc);
        f.mesh.material.opacity = 0.95 * (1.0 - t);
      }
    }

    if (state.focusedId && bodyVisuals.has(state.focusedId)) {
      camCtrl.desiredTarget.copy(bodyVisuals.get(state.focusedId).pivot.position);
    }
    updateCameraPosition();
    renderer.render(scene, camera);
    updateLabels();
  }
  animate();

  window.addEventListener("keydown", (e) => {
    if (e.key === "Escape") focusBody(null);
  });

  // Public bridge for WPF C# Host
  window.nbodyViewer = {
    initBodies,
    updateFrame,
    updatePositions,
    focusBody,
    setCameraView,
    resetTrails,
    setOptions,
  };

  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener("message", (ev) => {
      let msg = ev.data;
      if (typeof msg === "string") {
        try { msg = JSON.parse(msg); } catch { return; }
      }
      if (!msg || !msg.type) return;
      if (msg.type === "initScene") updateFrame(msg.payload);
      else if (msg.type === "updatePositions") updatePositions(msg.payload);
      else if (msg.type === "focusBody") focusBody(msg.id);
      else if (msg.type === "setCameraView") setCameraView(msg.mode);
      else if (msg.type === "setOptions") setOptions(msg.opts);
      else if (msg.type === "resetTrails") resetTrails();
    });
  }

  // Optional standalone ?demo=solar preview for browser visual QA
  if (window.location.search.includes("demo=solar")) {
    const demoBodies = [
      { id: "sun", name: "Mặt Trời", kind: "Star", mass: 1.0, pos: [0, 0, 0], vel: [0, 0, 0], radius: 0.76, color: "#FDB813", texture: "sun" },
      { id: "mercury", name: "Sao Thủy", kind: "Planet", mass: 1.66e-7, pos: [0.35, 0.16, 0.04], vel: [-4.15, 9.14, 1.1], radius: 0.075, color: "#9CA3AF", texture: "mercury" },
      { id: "venus", name: "Sao Kim", kind: "Planet", mass: 2.45e-6, pos: [-0.54, 0.48, 0.03], vel: [-4.9, -5.5, 0.3], radius: 0.145, color: "#F59E0B", texture: "venus" },
      { id: "earth", name: "Trái Đất", kind: "Planet", mass: 3.0e-6, pos: [0.85, 0.53, 0], vel: [-3.3, 5.3, 0], radius: 0.155, color: "#38BDF8", texture: "earth" },
      { id: "moon", name: "Mặt Trăng", kind: "Planet", mass: 3.6943e-8, pos: [0.85257, 0.53, 0], vel: [-3.3, 5.515, 0.019], orbital: { parentId: "earth", a: 0.00257, e: 0.055, period: 0.0748, relDist: 0.00257, relVel: 0.215 }, radius: 0.046, color: "#D1D5DB", texture: "moon" },
      { id: "mars", name: "Sao Hỏa", kind: "Planet", mass: 3.2e-7, pos: [-0.42, -1.46, 0.04], vel: [4.9, -1.4, -0.15], radius: 0.102, color: "#EF4444", texture: "mars" },
      { id: "jupiter", name: "Sao Mộc", kind: "Planet", mass: 9.55e-4, pos: [4.86, 1.85, 0.11], vel: [-0.98, 2.57, 0.05], radius: 0.38, color: "#FDBA74", texture: "jupiter" },
      { id: "saturn", name: "Sao Thổ", kind: "Planet", mass: 2.86e-4, pos: [-6.75, 6.72, 0.35], vel: [-1.43, -1.44, 0.08], radius: 0.32, color: "#FDE68A", texture: "saturn", hasRings: true },
      { id: "uranus", name: "Sao Thiên Vương", kind: "Planet", mass: 4.37e-5, pos: [13.5, -13.5, -0.22], vel: [1.01, 1.01, -0.02], radius: 0.215, color: "#67E8F9", texture: "uranus", hasRings: true },
      { id: "neptune", name: "Sao Hải Vương", kind: "Planet", mass: 5.15e-5, pos: [28.4, 9.8, 0.85], vel: [-0.37, 1.08, 0.03], radius: 0.205, color: "#3B82F6", texture: "neptune" },
    ];
    initBodies(demoBodies, "Solar System Demo • ISSInfo Proportions");
    const initAngles = demoBodies.map((b) => ({
      r: Math.hypot(b.pos[0], b.pos[1]),
      phi0: Math.atan2(b.pos[1], b.pos[0]),
      z: b.pos[2],
    }));
    // Warm up smooth dynamic fading trails (~90 steps)
    for (let step = 1; step <= 90; step++) {
      const ang = step * 0.035;
      for (let i = 0; i < demoBodies.length; i++) {
        const b = demoBodies[i];
        if (b.kind === "Star" || b.id === "moon") continue;
        const { r, phi0, z } = initAngles[i];
        const speed = 1.1 / Math.sqrt(r);
        b.pos = [r * Math.cos(phi0 + ang * speed), r * Math.sin(phi0 + ang * speed), z];
      }
      const earthDemo = demoBodies.find((x) => x.id === "earth");
      const moonDemo = demoBodies.find((x) => x.id === "moon");
      if (earthDemo && moonDemo) {
        const mAng = step * 0.45;
        moonDemo.pos = [
          earthDemo.pos[0] + 0.00257 * Math.cos(mAng),
          earthDemo.pos[1] + 0.00257 * Math.sin(mAng),
          earthDemo.pos[2] + 0.00022 * Math.sin(mAng),
        ];
      }
      updateFrame({ step, time: step * 0.01, sceneName: "Solar System Demo", bodies: demoBodies });
    }

    const params = new URLSearchParams(window.location.search);
    if (params.get("scale") === "true") {
      setOptions({ useLogScale: false });
    }
    if (params.get("guides") === "1") {
      state.showOrbitGuides = true;
      orbitGuidesGroup.visible = true;
    }
    const reqFocus = params.get("focus");
    if (reqFocus === "overview") {
      focusBody(null);
      camCtrl.desiredPitch = 0.56;
      camCtrl.desiredYaw = 0.45;
      camCtrl.desiredDistance = 23.0;
    } else if (reqFocus === "inner") {
      focusBody(null);
      camCtrl.desiredPitch = 0.65;
      camCtrl.desiredYaw = 0.35;
      camCtrl.desiredDistance = 3.2;
    } else if (reqFocus) {
      focusBody(reqFocus);
      if (reqFocus === "earth") {
        camCtrl.desiredPitch = 0.42;
        camCtrl.desiredYaw = 0.72;
      }
    } else {
      focusBody("earth");
    }
    camCtrl.target.copy(camCtrl.desiredTarget);
    camCtrl.distance = camCtrl.desiredDistance;
    camCtrl.yaw = camCtrl.desiredYaw;
    camCtrl.pitch = camCtrl.desiredPitch;
  }
})();
