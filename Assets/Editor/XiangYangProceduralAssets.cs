using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace XiangYang.Editor
{
    /// <summary>
    /// 100% pure-procedural architectural textures, chamfered meshes, curved sky dome, and 1024x1024 app icon
    /// for 《向阳》(XiangYang / Sunroom). Zero third-party assets, zero custom HLSL shaders.
    /// </summary>
    public static class XiangYangProceduralAssets
    {
        // =========================================================================
        // 1. Procedural Architectural Textures (PNG)
        // =========================================================================

        public static Texture2D BuildOakPlankFloorTexture(string texturesDir)
        {
            string path = $"{texturesDir}/FloorOakPlanks.png";
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            Color oakLight = Hex("#D6AE7B");
            Color oakMid = Hex("#C29561");
            Color oakDark = Hex("#9E7142");
            Color seamCol = Hex("#5E4024");

            const int plankRows = 8;
            const int plankCols = 2;

            for (int y = 0; y < size; ++y)
            {
                float v = (y + 0.5f) / size;
                int row = Mathf.FloorToInt(v * plankRows);
                float rowFrac = (v * plankRows) - row;
                float stagger = (row % 2 == 0) ? 0.0f : 0.47f;

                for (int x = 0; x < size; ++x)
                {
                    float u = (x + 0.5f) / size;
                    float su = Mathf.Repeat(u + stagger, 1.0f);
                    int col = Mathf.FloorToInt(su * plankCols);
                    float colFrac = (su * plankCols) - col;

                    // Deterministic per-plank tone variation
                    float hash = Hash01(row * 31 + col * 17 + 7);
                    Color baseCol = Color.Lerp(oakMid, oakLight, hash * 0.85f);

                    // Fine longitudinal oak wood grain
                    float grain =
                        0.5f * Mathf.Sin((v * 58f + hash * 19f + 0.25f * Mathf.Sin(u * 14f + row)) * Mathf.PI)
                        + 0.3f * Mathf.Sin((v * 140f + u * 5f + hash * 7f) * Mathf.PI)
                        + 0.2f * Mathf.Sin((v * 230f + hash * 31f) * Mathf.PI);
                    baseCol = Color.Lerp(baseCol, oakDark, Mathf.Clamp01((grain * 0.5f + 0.5f) * 0.22f));

                    // Crisp micro-bevel plank seam joints
                    float edgeV = Mathf.Min(rowFrac, 1f - rowFrac);
                    float edgeU = Mathf.Min(colFrac, 1f - colFrac);
                    float seamV = 1f - SmoothStep01(0.012f, 0.042f, edgeV);
                    float seamU = 1f - SmoothStep01(0.005f, 0.016f, edgeU);
                    float seam = Mathf.Clamp01(Mathf.Max(seamV, seamU));

                    Color finalCol = Color.Lerp(baseCol, seamCol, seam * 0.68f);
                    finalCol.a = 1f;
                    pixels[y * size + x] = finalCol;
                }
            }

            return SavePngTexture(path, tex, pixels, alphaIsTransparency: false, repeatWrap: true);
        }

        public static Texture2D BuildWallPlasterTexture(string texturesDir)
        {
            string path = $"{texturesDir}/WallPlaster.png";
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            Color lowCream = Hex("#EAE3D6");
            Color midCream = Hex("#F5F0E6");
            Color topCream = Hex("#FBF8F2");

            for (int y = 0; y < size; ++y)
            {
                float v = (y + 0.5f) / size;
                Color grad = v < 0.5f
                    ? Color.Lerp(lowCream, midCream, v * 2f)
                    : Color.Lerp(midCream, topCream, (v - 0.5f) * 2f);

                // Subtle ceiling/floor corner bounce AO
                float cornerAO = 1f - 0.06f * (1f - SmoothStep01(0f, 0.14f, v)) - 0.04f * SmoothStep01(0.88f, 1f, v);

                for (int x = 0; x < size; ++x)
                {
                    float n = (Hash01(x * 73 + y * 151) - 0.5f) * 0.022f;
                    Color c = grad * cornerAO;
                    c.r = Mathf.Clamp01(c.r + n);
                    c.g = Mathf.Clamp01(c.g + n);
                    c.b = Mathf.Clamp01(c.b + n);
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }

            return SavePngTexture(path, tex, pixels, alphaIsTransparency: false, repeatWrap: false);
        }

        public static Texture2D BuildLinenFabricTexture(string texturesDir)
        {
            string path = $"{texturesDir}/FabricLinen.png";
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            Color warpCol = Hex("#ECE4D8");
            Color weftCol = Hex("#DDD3C3");

            for (int y = 0; y < size; ++y)
            {
                float v = (y + 0.5f) / size;
                float edgeV = Mathf.Abs(v - 0.5f) * 2f;
                for (int x = 0; x < size; ++x)
                {
                    float u = (x + 0.5f) / size;
                    float edgeU = Mathf.Abs(u - 0.5f) * 2f;

                    float weave = 0.5f + 0.25f * Mathf.Sin(x * 1.4f) + 0.25f * Mathf.Sin(y * 1.4f);
                    float noise = (Hash01(x * 41 + y * 97) - 0.5f) * 0.04f;
                    Color c = Color.Lerp(weftCol, warpCol, Mathf.Clamp01(weave + noise));

                    // Gentle cushion seam shading near edges
                    float seamAO = 1f - SmoothStep01(0.82f, 1.0f, Mathf.Max(edgeU, edgeV)) * 0.14f;
                    c *= seamAO;
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }

            return SavePngTexture(path, tex, pixels, alphaIsTransparency: false, repeatWrap: false);
        }

        public static Texture2D BuildWovenRugTexture(string texturesDir)
        {
            string path = $"{texturesDir}/RugPattern.png";
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            Color sandBase = Hex("#E2D9C9");
            Color sandRib = Hex("#D5C9B5");
            Color terraTrim = Hex("#C27352");

            for (int y = 0; y < size; ++y)
            {
                float v = (y + 0.5f) / size;
                float dv = Mathf.Abs(v - 0.5f) * 2f;
                for (int x = 0; x < size; ++x)
                {
                    float u = (x + 0.5f) / size;
                    float du = Mathf.Abs(u - 0.5f) * 2f;
                    float edge = Mathf.Max(du, dv);

                    float rib = 0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 64f);
                    Color c = Color.Lerp(sandRib, sandBase, rib * 0.55f + 0.25f);

                    float borderBand = SmoothBand(edge, 0.84f, 0.90f, 0.018f);
                    float innerLine = SmoothBand(edge, 0.76f, 0.785f, 0.012f);
                    c = Color.Lerp(c, terraTrim, Mathf.Clamp01(borderBand * 0.65f + innerLine * 0.35f));

                    float edgeAO = 1f - SmoothStep01(0.93f, 1.0f, edge) * 0.22f;
                    c *= edgeAO;
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }

            return SavePngTexture(path, tex, pixels, alphaIsTransparency: false, repeatWrap: false);
        }

        public static Texture2D BuildOppositeBuildingFacadeTexture(string texturesDir)
        {
            string path = $"{texturesDir}/OppBuildingFacade.png";
            const int width = 256;
            const int height = 512;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];

            Color concreteLight = Hex("#8B95A3");
            Color concreteDark = Hex("#687382");
            Color balconyShadow = Hex("#4B5563");
            Color windowGlass = Hex("#2B3646");
            Color windowRefl = Hex("#4E637A");

            const int floors = 18;
            const int bays = 6;

            for (int y = 0; y < height; ++y)
            {
                float v = (y + 0.5f) / height;
                float floorF = v * floors;
                float fLocal = floorF - Mathf.Floor(floorF); // 0..1 within one floor

                // Vertical elevation lightening toward upper stories
                Color wallBase = Color.Lerp(concreteDark, concreteLight, SmoothStep01(0f, 1f, v));

                for (int x = 0; x < width; ++x)
                {
                    float u = (x + 0.5f) / width;
                    float bayF = u * bays;
                    float bLocal = bayF - Mathf.Floor(bayF);

                    Color c = wallBase;
                    // Floor slab line + underside balcony shadow
                    if (fLocal < 0.14f)
                    {
                        c = Color.Lerp(wallBase, balconyShadow, 0.55f);
                    }
                    else if (fLocal > 0.22f && fLocal < 0.78f && bLocal > 0.14f && bLocal < 0.86f)
                    {
                        // Apartment window pane with subtle vertical mullion & sky reflection
                        bool isMullion = Mathf.Abs(bLocal - 0.50f) < 0.03f;
                        if (isMullion)
                        {
                            c = concreteDark;
                        }
                        else
                        {
                            float paneV = (fLocal - 0.22f) / 0.56f;
                            c = Color.Lerp(windowGlass, windowRefl, paneV * 0.55f);
                        }
                    }

                    c.a = 1f;
                    pixels[y * width + x] = c;
                }
            }

            return SavePngTexture(path, tex, pixels, alphaIsTransparency: false, repeatWrap: false);
        }

        public static Texture2D BuildSkyGradientTexture(
            string texturesDir,
            string fileName,
            Color horizonCol,
            Color midCol,
            Color zenithCol,
            Color sunGlowCol,
            float glowStrength)
        {
            string path = $"{texturesDir}/{fileName}";
            const int width = 256;
            const int height = 256;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * height];

            for (int y = 0; y < height; ++y)
            {
                float v = (y + 0.5f) / height;
                // Smooth atmospheric curve tuned to the exact window viewing band (v in [0.17..0.58])!
                Color band;
                if (v < 0.22f)
                {
                    band = horizonCol;
                }
                else if (v < 0.44f)
                {
                    band = Color.Lerp(horizonCol, midCol, SmoothStep01(0.22f, 0.44f, v));
                }
                else
                {
                    band = Color.Lerp(midCol, zenithCol, SmoothStep01(0.44f, 0.86f, v));
                }

                for (int x = 0; x < width; ++x)
                {
                    float u = (x + 0.5f) / width;
                    float du = (u - 0.50f) * 2.2f;
                    float dv = (v - 0.34f) * 3.0f;
                    float glow = Mathf.Exp(-(du * du * 1.15f + dv * dv * 1.80f)) * glowStrength;
                    Color c = Color.Lerp(band, sunGlowCol, Mathf.Clamp01(glow));

                    // Delicate high-altitude sunlit atmospheric wisps in the window band (v in [0.28..0.56])
                    float cloudEnv = SmoothStep01(0.24f, 0.34f, v) * (1f - SmoothStep01(0.50f, 0.64f, v));
                    float wisp =
                        0.50f * Mathf.Sin(u * 13.0f + v * 19.0f)
                        + 0.30f * Mathf.Sin(u * 29.0f - v * 11.0f + 1.4f)
                        + 0.20f * Mathf.Cos(u * 43.0f + v * 31.0f);
                    float cloudMask = SmoothStep01(0.25f, 0.85f, wisp) * cloudEnv * 0.16f;
                    c = Color.Lerp(c, sunGlowCol, cloudMask);

                    c.a = 1f;
                    pixels[y * width + x] = c;
                }
            }

            return SavePngTexture(path, tex, pixels, alphaIsTransparency: false, repeatWrap: false);
        }

        public static Texture2D BuildSunPatchSoftTexture(string texturesDir)
        {
            string path = $"{texturesDir}/SunPatchSoft.png";
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; ++y)
            {
                float v = (y + 0.5f) / size;
                float edgeV = Mathf.Min(v, 1f - v);
                for (int x = 0; x < size; ++x)
                {
                    float u = (x + 0.5f) / size;
                    float edgeU = Mathf.Min(u, 1f - u);
                    float edge = Mathf.Min(edgeU, edgeV);

                    // Crisp architectural window-pane sunlight patch: sharp 4.0% (3-5% target) penumbra feather so mullions read cleanly!
                    float alpha = SmoothStep01(0.0f, 0.040f, edge);
                    float coreBoost = SmoothStep01(0.04f, 0.22f, edge) * 0.08f;
                    Color c = new Color(
                        1.00f,
                        Mathf.Clamp01(0.975f + coreBoost * 0.25f),
                        Mathf.Clamp01(0.910f + coreBoost * 0.50f),
                        alpha);
                    pixels[y * size + x] = c;
                }
            }

            return SavePngTexture(path, tex, pixels, alphaIsTransparency: true, repeatWrap: false);
        }

        public static Texture2D BuildSunBeamFadeTexture(string texturesDir)
        {
            string path = $"{texturesDir}/SunBeamFade.png";
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; ++y)
            {
                // v=1 near bright window glass, v=0 softly dissipating onto floorboards/sofa
                float v = (y + 0.5f) / size;
                float longitudinal = Mathf.Lerp(0.16f, 1.00f, SmoothStep01(0.0f, 0.85f, v))
                    * (1f - SmoothStep01(0.92f, 1.0f, v) * 0.18f);

                for (int x = 0; x < size; ++x)
                {
                    float u = (x + 0.5f) / size;
                    float edgeU = Mathf.Min(u, 1f - u);
                    float sideFade = SmoothStep01(0.0f, 0.24f, edgeU);
                    float dustStreak = 0.86f + 0.14f * Mathf.Sin(u * Mathf.PI * 8f);

                    float alpha = Mathf.Clamp01(longitudinal * sideFade * dustStreak);
                    pixels[y * size + x] = new Color(1.0f, 0.96f, 0.84f, alpha);
                }
            }

            return SavePngTexture(path, tex, pixels, alphaIsTransparency: true, repeatWrap: false);
        }

        public static Texture2D BuildHudBevelTexture(string texturesDir)
        {
            string path = $"{texturesDir}/HudBevelAO.png";
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; ++y)
            {
                float v = (y + 0.5f) / size;
                float vert = Mathf.Lerp(0.74f, 1.00f, SmoothStep01(0f, 0.92f, v));
                for (int x = 0; x < size; ++x)
                {
                    float u = (x + 0.5f) / size;
                    float edge = Mathf.Max(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) * 2f;
                    float sheen = SmoothStep01(0.75f, 0.97f, edge) * 0.14f;
                    float lum = Mathf.Clamp01(vert + sheen);
                    pixels[y * size + x] = new Color(lum, lum, Mathf.Clamp01(lum * 1.02f), 1f);
                }
            }

            return SavePngTexture(path, tex, pixels, alphaIsTransparency: false, repeatWrap: false);
        }

        /// <summary>
        /// Generates original 1024x1024 architectural launcher icon for 《向阳》:
        /// Glowing golden sun casting a crisp diagonal sunlit trapezoid through a minimalist casement window.
        /// </summary>
        public static Texture2D BuildAppIconTexture(string iconPath)
        {
            const int size = 1024;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];

            Color bgBottom = Hex("#141B29");
            Color bgTop = Hex("#243552");
            Color warmSky = Hex("#F59E0B");
            Color sunCore = Hex("#FFF6CC");
            Color sunBeam = Hex("#FFD166");
            Color frameCharcoal = Hex("#1C2330");
            Color oakFloor = Hex("#9E6F42");
            Color litFloor = Hex("#FFE08A");

            for (int y = 0; y < size; ++y)
            {
                float v = (y + 0.5f) / size; // 0 = bottom, 1 = top
                for (int x = 0; x < size; ++x)
                {
                    float u = (x + 0.5f) / size;

                    // Architectural deep twilight-indigo backdrop with subtle warm radial wash
                    Color c = Color.Lerp(bgBottom, bgTop, v);
                    float sunDx = u - 0.64f;
                    float sunDy = v - 0.66f;
                    float sunDist = Mathf.Sqrt(sunDx * sunDx + sunDy * sunDy);

                    // Golden solar arc ring overhead
                    float arcR = Mathf.Sqrt((u - 0.50f) * (u - 0.50f) + (v - 0.34f) * (v - 0.34f));
                    float arcRing = SmoothBand(arcR, 0.385f, 0.405f, 0.008f) * SmoothStep01(0.34f, 0.42f, v);
                    c = Color.Lerp(c, sunBeam, arcRing * 0.72f);

                    // Glowing Sun disc + atmospheric halo
                    float halo = Mathf.Exp(-sunDist * sunDist * 14f);
                    float disc = 1f - SmoothStep01(0.115f, 0.125f, sunDist);
                    c = Color.Lerp(c, warmSky, Mathf.Clamp01(halo * 0.75f));
                    c = Color.Lerp(c, sunCore, disc);

                    // Warm floor strip at bottom (v < 0.29)
                    if (v < 0.29f)
                    {
                        float floorGrad = SmoothStep01(0.0f, 0.29f, v);
                        c = Color.Lerp(oakFloor * 0.65f, oakFloor, floorGrad);

                        // Golden sunlit trapezoid cast diagonally from the window onto the floorboards!
                        float leftSlope = 0.15f + (v / 0.29f) * 0.14f;
                        float rightSlope = 0.68f + (v / 0.29f) * 0.14f;
                        if (u > leftSlope && u < rightSlope && v > 0.06f && v < 0.27f)
                        {
                            float edgeSoft = Mathf.Min(
                                Mathf.Min(u - leftSlope, rightSlope - u),
                                Mathf.Min(v - 0.06f, 0.27f - v));
                            float patchMask = SmoothStep01(0.0f, 0.025f, edgeSoft);
                            c = Color.Lerp(c, litFloor, patchMask * 0.90f);
                        }
                    }

                    // Diagonal translucent golden sunbeam connecting window to floor patch
                    float beamLeft = 0.24f + ((v - 0.26f) / 0.48f) * 0.16f;
                    float beamRight = 0.76f + ((v - 0.26f) / 0.48f) * 0.10f;
                    if (v >= 0.26f && v <= 0.76f && u >= beamLeft && u <= beamRight)
                    {
                        float bEdge = Mathf.Min(u - beamLeft, beamRight - u);
                        float bMask = SmoothStep01(0f, 0.04f, bEdge) * SmoothStep01(0.76f, 0.28f, v);
                        c = Color.Lerp(c, sunBeam, bMask * 0.34f);
                    }

                    // Minimalist crisp architectural window casement frame framing the sun!
                    bool inOuterWin = (u >= 0.22f && u <= 0.78f && v >= 0.30f && v <= 0.80f);
                    bool inInnerWin = (u >= 0.265f && u <= 0.735f && v >= 0.345f && v <= 0.755f);
                    bool isVertMullion = inOuterWin && Mathf.Abs(u - 0.50f) < 0.016f;
                    bool isHorizMullion = inOuterWin && Mathf.Abs(v - 0.49f) < 0.014f;
                    bool isSill = (u >= 0.19f && u <= 0.81f && v >= 0.28f && v <= 0.315f);
                    if ((inOuterWin && !inInnerWin) || isVertMullion || isHorizMullion || isSill)
                    {
                        c = isSill ? Hex("#E8D6B9") : frameCharcoal;
                    }

                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            Directory.CreateDirectory(Path.GetDirectoryName(iconPath));
            File.WriteAllBytes(iconPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(iconPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.isReadable = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
        }

        // =========================================================================
        // 2. Procedural Architectural Meshes (.asset)
        // =========================================================================

        public static Mesh BuildChamferedBoxMesh(string meshesDir)
        {
            string path = $"{meshesDir}/ChamferedBox.asset";
            float[] stops = { -0.500f, -0.460f, -0.405f, 0.405f, 0.460f, 0.500f };
            const float bevel = 0.085f;
            const float inner = 0.5f - bevel;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3[] faceNormals = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            Vector3[] faceTangents = { Vector3.right, Vector3.left, Vector3.back, Vector3.forward, Vector3.right, Vector3.right };
            Vector3[] faceBitangents = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.back, Vector3.forward };

            int res = stops.Length - 1;
            for (int f = 0; f < 6; ++f)
            {
                int baseVert = verts.Count;
                Vector3 n = faceNormals[f];
                Vector3 t = faceTangents[f];
                Vector3 b = faceBitangents[f];

                for (int j = 0; j <= res; ++j)
                {
                    float sv = stops[j];
                    for (int i = 0; i <= res; ++i)
                    {
                        float su = stops[i];
                        Vector3 cubePt = n * 0.5f + t * su + b * sv;
                        Vector3 clamped = new Vector3(
                            Mathf.Clamp(cubePt.x, -inner, inner),
                            Mathf.Clamp(cubePt.y, -inner, inner),
                            Mathf.Clamp(cubePt.z, -inner, inner));
                        Vector3 diff = cubePt - clamped;
                        Vector3 normal = diff.sqrMagnitude > 1e-6f ? diff.normalized : n;
                        Vector3 pos = clamped + normal * bevel;

                        verts.Add(pos);
                        norms.Add(normal);
                        uvs.Add(new Vector2(su + 0.5f, sv + 0.5f));
                    }
                }

                int stride = res + 1;
                for (int j = 0; j < res; ++j)
                {
                    for (int i = 0; i < res; ++i)
                    {
                        int v00 = baseVert + j * stride + i;
                        int v10 = v00 + 1;
                        int v01 = v00 + stride;
                        int v11 = v01 + 1;
                        Vector3 e1 = verts[v01] - verts[v00];
                        Vector3 e2 = verts[v10] - verts[v00];
                        if (Vector3.Dot(Vector3.Cross(e1, e2), n) >= 0f)
                        {
                            tris.Add(v00); tris.Add(v01); tris.Add(v10);
                            tris.Add(v10); tris.Add(v01); tris.Add(v11);
                        }
                        else
                        {
                            tris.Add(v00); tris.Add(v10); tris.Add(v01);
                            tris.Add(v10); tris.Add(v11); tris.Add(v01);
                        }
                    }
                }
            }

            var mesh = new Mesh { name = "ChamferedBox" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return SaveOrReplaceMeshAsset(path, mesh);
        }

        public static Mesh BuildChamferedCylinderMesh(string meshesDir)
        {
            string path = $"{meshesDir}/ChamferedCylinder.asset";
            const int sides = 20;
            Vector2[] profile =
            {
                new Vector2(-0.500f, 0.001f),
                new Vector2(-0.500f, 0.430f),
                new Vector2(-0.475f, 0.480f),
                new Vector2(-0.435f, 0.500f),
                new Vector2( 0.435f, 0.500f),
                new Vector2( 0.475f, 0.480f),
                new Vector2( 0.500f, 0.430f),
                new Vector2( 0.500f, 0.001f)
            };
            return BuildLatheMesh(path, "ChamferedCylinder", sides, profile);
        }

        public static Mesh BuildLampShadeMesh(string meshesDir)
        {
            string path = $"{meshesDir}/LampShadeCone.asset";
            const int sides = 24;
            Vector2[] profile =
            {
                new Vector2(-0.50f, 0.46f),
                new Vector2(-0.50f, 0.50f),
                new Vector2( 0.50f, 0.34f),
                new Vector2( 0.50f, 0.30f),
                new Vector2(-0.46f, 0.46f)
            };
            return BuildLatheMesh(path, "LampShadeCone", sides, profile);
        }

        public static Mesh BuildSmoothSphereMesh(string meshesDir)
        {
            string path = $"{meshesDir}/SmoothSphere.asset";
            const int lonSegs = 24;
            const int latSegs = 14;
            const float radius = 0.5f;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int lat = 0; lat <= latSegs; ++lat)
            {
                float v = lat / (float)latSegs;
                float phi = (v - 0.5f) * Mathf.PI;
                float y = Mathf.Sin(phi);
                float r = Mathf.Cos(phi);

                for (int lon = 0; lon <= lonSegs; ++lon)
                {
                    float u = lon / (float)lonSegs;
                    float theta = u * Mathf.PI * 2f;
                    Vector3 n = new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
                    verts.Add(n * radius);
                    norms.Add(n);
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = lonSegs + 1;
            for (int lat = 0; lat < latSegs; ++lat)
            {
                for (int lon = 0; lon < lonSegs; ++lon)
                {
                    int i00 = lat * stride + lon;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;
                    tris.Add(i00); tris.Add(i01); tris.Add(i10);
                    tris.Add(i10); tris.Add(i01); tris.Add(i11);
                }
            }

            var mesh = new Mesh { name = "SmoothSphere" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return SaveOrReplaceMeshAsset(path, mesh);
        }

        public static Mesh BuildArcCapsuleMesh(string meshesDir)
        {
            string path = $"{meshesDir}/ArcCapsule.asset";
            const int sides = 10;
            const float halfCyl = 0.78f;
            const float capTip = 1.0f;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            verts.Add(new Vector3(0f, -capTip, 0f)); norms.Add(Vector3.down); uvs.Add(new Vector2(0.5f, 0f));
            for (int i = 0; i < sides; ++i)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a), sz = Mathf.Sin(a);
                verts.Add(new Vector3(cx, -halfCyl, sz));
                norms.Add(new Vector3(cx, -0.3f, sz).normalized);
                uvs.Add(new Vector2(i / (float)sides, 0.25f));
            }
            for (int i = 0; i < sides; ++i)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a), sz = Mathf.Sin(a);
                verts.Add(new Vector3(cx, halfCyl, sz));
                norms.Add(new Vector3(cx, 0.3f, sz).normalized);
                uvs.Add(new Vector2(i / (float)sides, 0.75f));
            }
            int topTip = verts.Count;
            verts.Add(new Vector3(0f, capTip, 0f)); norms.Add(Vector3.up); uvs.Add(new Vector2(0.5f, 1f));

            for (int i = 0; i < sides; ++i)
            {
                int next = (i + 1) % sides;
                int b0 = 1 + i, b1 = 1 + next;
                int t0 = 1 + sides + i, t1 = 1 + sides + next;
                tris.Add(0); tris.Add(b0); tris.Add(b1);
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
                tris.Add(topTip); tris.Add(t1); tris.Add(t0);
            }

            var mesh = new Mesh { name = "ArcCapsule" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return SaveOrReplaceMeshAsset(path, mesh);
        }

        /// <summary>
        /// Sweeping 150-degree curved panoramic sky cyclorama outside the apartment window (normals facing inward toward room).
        /// </summary>
        public static Mesh BuildSkyCurvedCycloramaMesh(string meshesDir)
        {
            string path = $"{meshesDir}/SkyCurvedCyclorama.asset";
            const int hSegs = 24;
            const int vSegs = 12;
            const float radius = 11.5f;
            const float minY = -2.5f;
            const float maxY = 12.5f;
            const float halfArcDeg = 75f;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int j = 0; j <= vSegs; ++j)
            {
                float v = j / (float)vSegs;
                float y = Mathf.Lerp(minY, maxY, v);
                for (int i = 0; i <= hSegs; ++i)
                {
                    float u = i / (float)hSegs;
                    float angRad = Mathf.Lerp(-halfArcDeg, halfArcDeg, u) * Mathf.Deg2Rad;
                    float x = Mathf.Sin(angRad) * radius;
                    float z = Mathf.Cos(angRad) * radius;
                    verts.Add(new Vector3(x, y, z));
                    norms.Add(new Vector3(-Mathf.Sin(angRad), 0f, -Mathf.Cos(angRad)));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = hSegs + 1;
            for (int j = 0; j < vSegs; ++j)
            {
                for (int i = 0; i < hSegs; ++i)
                {
                    int i00 = j * stride + i;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;
                    // Inward-facing winding (viewed from origin looking toward +Z)
                    tris.Add(i00); tris.Add(i01); tris.Add(i10);
                    tris.Add(i10); tris.Add(i01); tris.Add(i11);
                }
            }

            var mesh = new Mesh { name = "SkyCurvedCyclorama" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return SaveOrReplaceMeshAsset(path, mesh);
        }

        /// <summary>
        /// Origin-centered symmetric double-sided unit XZ wafer mesh ([-0.5..+0.5] x [-0.001..+0.001] x [-0.5..+0.5])
        /// for Transform-driven sunlit patch slabs. Symmetric AABB guarantees zero glTF Z-flip frustum culling bugs.
        /// </summary>
        public static Mesh BuildSunQuadXZMesh(string meshesDir)
        {
            string path = $"{meshesDir}/SunQuadXZ.asset";
            const float hy = 0.001f;
            var verts = new[]
            {
                // Top face (+Y)
                new Vector3(-0.5f,  hy, -0.5f),
                new Vector3(-0.5f,  hy,  0.5f),
                new Vector3( 0.5f,  hy,  0.5f),
                new Vector3( 0.5f,  hy, -0.5f),
                // Bottom face (-Y)
                new Vector3(-0.5f, -hy, -0.5f),
                new Vector3(-0.5f, -hy,  0.5f),
                new Vector3( 0.5f, -hy,  0.5f),
                new Vector3( 0.5f, -hy, -0.5f),
            };
            var norms = new[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                Vector3.down, Vector3.down, Vector3.down, Vector3.down
            };
            var uvs = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f)
            };
            var tris = new[]
            {
                0, 1, 2, 0, 2, 3,
                4, 6, 5, 4, 7, 6
            };

            var mesh = new Mesh { name = "SunQuadXZ" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return SaveOrReplaceMeshAsset(path, mesh);
        }

        /// <summary>
        /// Origin-centered symmetric double-sided unit XY ribbon mesh ([-0.5..+0.5] x [-0.5..+0.5] x [-0.001..+0.001])
        /// for Transform-driven volumetric golden sunbeam curtains (v=1 at +Y window end, v=0 at -Y landing end).
        /// </summary>
        public static Mesh BuildSunBeamRibbonMesh(string meshesDir)
        {
            string path = $"{meshesDir}/SunBeamRibbon.asset";
            const float hz = 0.001f;
            var verts = new[]
            {
                // Front face (-Z)
                new Vector3(-0.5f, -0.5f, -hz),
                new Vector3(-0.5f,  0.5f, -hz),
                new Vector3( 0.5f,  0.5f, -hz),
                new Vector3( 0.5f, -0.5f, -hz),
                // Back face (+Z)
                new Vector3(-0.5f, -0.5f,  hz),
                new Vector3(-0.5f,  0.5f,  hz),
                new Vector3( 0.5f,  0.5f,  hz),
                new Vector3( 0.5f, -0.5f,  hz),
            };
            var norms = new[]
            {
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward
            };
            var uvs = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f)
            };
            var tris = new[]
            {
                0, 1, 2, 0, 2, 3,
                4, 6, 5, 4, 7, 6
            };

            var mesh = new Mesh { name = "SunBeamRibbon" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return SaveOrReplaceMeshAsset(path, mesh);
        }

        /// <summary>
        /// Origin-centered symmetric floor-to-ceiling sinusoidal pleated sheer linen curtain drape mesh
        /// spanning exactly [-0.5..+0.5] on X, Y, Z (zero Z-flip AABB culling issues in SpatialAdapter GLB).
        /// </summary>
        public static Mesh BuildSheerCurtainMesh(string meshesDir)
        {
            string path = $"{meshesDir}/SheerCurtainDrape.asset";
            const int cols = 28;
            const int rows = 14;
            const float pleats = 5.5f;

            var verts = new List<Vector3>((cols + 1) * (rows + 1));
            var uvs = new List<Vector2>((cols + 1) * (rows + 1));
            var tris = new List<int>(cols * rows * 6);

            // Pre-compute raw Z wave so we normalize exact minZ = -0.5, maxZ = +0.5 for strict origin symmetry
            var rawZ = new float[(rows + 1) * (cols + 1)];
            float zMin = float.MaxValue, zMax = float.MinValue;
            for (int r = 0; r <= rows; ++r)
            {
                float v = r / (float)rows; // 0 bottom, 1 top
                // Pleats gather crisply at top rod and soften gracefully toward floor hem
                float foldAmp = Mathf.Lerp(0.46f, 0.50f, v);
                float gentleSway = Mathf.Sin(v * Mathf.PI) * 0.04f;
                for (int c = 0; c <= cols; ++c)
                {
                    float u = c / (float)cols;
                    float z = Mathf.Sin(u * pleats * Mathf.PI * 2f) * foldAmp + gentleSway;
                    int idx = r * (cols + 1) + c;
                    rawZ[idx] = z;
                    if (z < zMin) zMin = z;
                    if (z > zMax) zMax = z;
                }
            }

            float zMid = 0.5f * (zMin + zMax);
            float zHalf = Mathf.Max(1e-4f, 0.5f * (zMax - zMin));

            for (int r = 0; r <= rows; ++r)
            {
                float v = r / (float)rows;
                float y = v - 0.5f;
                for (int c = 0; c <= cols; ++c)
                {
                    float u = c / (float)cols;
                    float x = u - 0.5f;
                    float z = ((rawZ[r * (cols + 1) + c] - zMid) / zHalf) * 0.5f;
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = cols + 1;
            for (int r = 0; r < rows; ++r)
            {
                for (int c = 0; c < cols; ++c)
                {
                    int i00 = r * stride + c;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;
                    // Front-facing toward room (-Z)
                    tris.Add(i00); tris.Add(i01); tris.Add(i10);
                    tris.Add(i10); tris.Add(i01); tris.Add(i11);
                }
            }

            var mesh = new Mesh { name = "SheerCurtainDrape" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return SaveOrReplaceMeshAsset(path, mesh);
        }

        public static Mesh SaveOrReplaceMeshAsset(string assetPath, Mesh freshMesh)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(freshMesh, existing);
                Object.DestroyImmediate(freshMesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(freshMesh, assetPath);
            return freshMesh;
        }

        private static Mesh BuildLatheMesh(string path, string meshName, int sides, Vector2[] profile)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            int rings = profile.Length;
            for (int r = 0; r < rings; ++r)
            {
                float y = profile[r].x;
                float rad = profile[r].y;
                float v = r / (float)(rings - 1);
                for (int s = 0; s <= sides; ++s)
                {
                    float u = s / (float)sides;
                    float a = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = sides + 1;
            for (int r = 0; r < rings - 1; ++r)
            {
                for (int s = 0; s < sides; ++s)
                {
                    int i00 = r * stride + s;
                    int i10 = i00 + 1;
                    int i01 = i00 + stride;
                    int i11 = i01 + 1;
                    tris.Add(i00); tris.Add(i01); tris.Add(i10);
                    tris.Add(i10); tris.Add(i01); tris.Add(i11);
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveOrReplaceMeshAsset(path, mesh);
        }

        private static Texture2D SavePngTexture(string path, Texture2D tex, Color32[] pixels, bool alphaIsTransparency, bool repeatWrap)
        {
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaSource = alphaIsTransparency ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                importer.alphaIsTransparency = alphaIsTransparency;
                importer.isReadable = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = repeatWrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Mathf.Abs(denom) < 1e-6f)
                return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / denom);
            return t * t * (3f - 2f * t);
        }

        private static float SmoothBand(float value, float edgeLow, float edgeHigh, float feather)
        {
            float rise = SmoothStep01(edgeLow - feather, edgeLow + feather, value);
            float fall = 1f - SmoothStep01(edgeHigh - feather, edgeHigh + feather, value);
            return Mathf.Clamp01(rise * fall);
        }

        private static float Hash01(int seed)
        {
            unchecked
            {
                uint n = (uint)seed;
                n = (n << 13) ^ n;
                n = n * (n * n * 15731u + 789221u) + 1376312589u;
                return (n & 0x7FFFFFFFu) / (float)0x7FFFFFFFu;
            }
        }
    }
}
