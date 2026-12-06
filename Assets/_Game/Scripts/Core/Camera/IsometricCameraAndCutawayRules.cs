using System;

namespace JogoIncremental.Core
{
    /// <summary>
    /// Retângulo axial 2D no plano horizontal XZ (em metros reais).
    /// </summary>
    public readonly struct RectXZ : IEquatable<RectXZ>
    {
        public readonly float MinX;
        public readonly float MinZ;
        public readonly float MaxX;
        public readonly float MaxZ;

        public RectXZ(float minX, float minZ, float maxX, float maxZ)
        {
            if (minX <= maxX)
            {
                MinX = minX;
                MaxX = maxX;
            }
            else
            {
                MinX = maxX;
                MaxX = minX;
            }

            if (minZ <= maxZ)
            {
                MinZ = minZ;
                MaxZ = maxZ;
            }
            else
            {
                MinZ = maxZ;
                MaxZ = minZ;
            }
        }

        public float Width => MaxX - MinX;
        public float Depth => MaxZ - MinZ;
        public float Area => Width * Depth;
        public Vec2 Center => new Vec2((MinX + MaxX) * 0.5f, (MinZ + MaxZ) * 0.5f);

        public bool Contains(Vec2 point, float margin = 0f) =>
            point.X >= MinX - margin &&
            point.X <= MaxX + margin &&
            point.Z >= MinZ - margin &&
            point.Z <= MaxZ + margin;

        public bool OverlapsInterior(RectXZ other, float epsilon = 1e-3f) =>
            MinX < other.MaxX - epsilon &&
            MaxX > other.MinX + epsilon &&
            MinZ < other.MaxZ - epsilon &&
            MaxZ > other.MinZ + epsilon;

        public Vec2 Clamp(Vec2 point) =>
            new Vec2(
                TacticalPrimitives.Clamp(point.X, MinX, MaxX),
                TacticalPrimitives.Clamp(point.Z, MinZ, MaxZ));

        public bool Equals(RectXZ other) =>
            MinX.Equals(other.MinX) && MinZ.Equals(other.MinZ) &&
            MaxX.Equals(other.MaxX) && MaxZ.Equals(other.MaxZ);

        public override bool Equals(object obj) => obj is RectXZ other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(MinX, MinZ, MaxX, MaxZ);
        public override string ToString() => $"[{MinX:0.##}..{MaxX:0.##}, {MinZ:0.##}..{MaxZ:0.##}]";
    }

    /// <summary>
    /// Estado de trauma e tremor cinematográfico da câmera tática (explosões, rajadas pesadas, arrombamentos).
    /// </summary>
    public struct CameraTraumaState
    {
        public float Trauma01;
        public float PhaseTimeSeconds;
        public uint Seed;

        public CameraTraumaState(uint seed = 0xA55A1701u)
        {
            Trauma01 = 0f;
            PhaseTimeSeconds = 0f;
            Seed = seed == 0u ? 0xA55A1701u : seed;
        }

        public float ShakeIntensity01 => Trauma01 * Trauma01;
    }

    /// <summary>
    /// Amostra de deslocamento e rotação produzida pelo camera shake num frame.
    /// </summary>
    public readonly struct CameraShakeSample
    {
        public readonly Vec2 PlanarOffsetXZ;
        public readonly float PitchOffsetDeg;
        public readonly float RollOffsetDeg;

        public CameraShakeSample(Vec2 planarOffsetXZ, float pitchOffsetDeg, float rollOffsetDeg)
        {
            PlanarOffsetXZ = planarOffsetXZ;
            PitchOffsetDeg = pitchOffsetDeg;
            RollOffsetDeg = rollOffsetDeg;
        }

        public static readonly CameraShakeSample Zero = new CameraShakeSample(Vec2.Zero, 0f, 0f);
    }

    /// <summary>
    /// Pose 3D completa calculada pela regra pura da câmera teleobjetiva isométrica.
    /// </summary>
    public readonly struct IsometricCameraPose
    {
        public readonly Vec2 FocusPointXZ;
        public readonly float FocusHeightY;
        public readonly float CameraPosX;
        public readonly float CameraPosY;
        public readonly float CameraPosZ;
        public readonly float PitchDegrees;
        public readonly float YawDegrees;
        public readonly float RollDegrees;
        public readonly float FovDegrees;
        public readonly float BoomDistanceMeters;

        public IsometricCameraPose(
            Vec2 focusPointXZ,
            float focusHeightY,
            float cameraPosX,
            float cameraPosY,
            float cameraPosZ,
            float pitchDegrees,
            float yawDegrees,
            float rollDegrees,
            float fovDegrees,
            float boomDistanceMeters)
        {
            FocusPointXZ = focusPointXZ;
            FocusHeightY = focusHeightY;
            CameraPosX = cameraPosX;
            CameraPosY = cameraPosY;
            CameraPosZ = cameraPosZ;
            PitchDegrees = pitchDegrees;
            YawDegrees = yawDegrees;
            RollDegrees = rollDegrees;
            FovDegrees = fovDegrees;
            BoomDistanceMeters = boomDistanceMeters;
        }
    }

    /// <summary>
    /// Metadados geométricos puros de um trecho de parede sujeito a recorte (cutaway) de maquete arquitetônica.
    /// </summary>
    public struct CutawayWallDescriptor
    {
        public int WallId;
        public Vec2 A;
        public Vec2 B;
        public bool IsExteriorWall;
        /// <summary>Normal unitária apontando para fora do prédio (apenas relevante quando <see cref="IsExteriorWall"/> = true).</summary>
        public Vec2 OutwardNormal;
        public int RoomA;
        public int RoomB;
        public float FullHeightMeters;
        public float CutBaseboardHeightMeters;
        public bool NeverCut;

        public CutawayWallDescriptor(
            int wallId,
            Vec2 a,
            Vec2 b,
            bool isExteriorWall,
            Vec2 outwardNormal,
            int roomA = -1,
            int roomB = -1,
            float fullHeightMeters = IsometricCameraAndCutawayRules.DefaultFullWallHeightMeters,
            float cutBaseboardHeightMeters = IsometricCameraAndCutawayRules.DefaultCutawayHeightMeters,
            bool neverCut = false)
        {
            WallId = wallId;
            A = a;
            B = b;
            IsExteriorWall = isExteriorWall;
            OutwardNormal = outwardNormal.NormalizedOrZero();
            RoomA = roomA;
            RoomB = roomB;
            FullHeightMeters = fullHeightMeters > 0.5f ? fullHeightMeters : IsometricCameraAndCutawayRules.DefaultFullWallHeightMeters;
            CutBaseboardHeightMeters = cutBaseboardHeightMeters > 0.1f ? cutBaseboardHeightMeters : IsometricCameraAndCutawayRules.DefaultCutawayHeightMeters;
            NeverCut = neverCut;
        }

        public Vec2 Midpoint => new Vec2((A.X + B.X) * 0.5f, (A.Z + B.Z) * 0.5f);

        public Vec2 ClosestPoint(Vec2 p)
        {
            Vec2 ab = B - A;
            float lenSq = ab.LengthSq;
            if (lenSq <= 1e-8f)
                return A;
            float t = TacticalPrimitives.Clamp01(Vec2.Dot(p - A, ab) / lenSq);
            return new Vec2(A.X + ab.X * t, A.Z + ab.Z * t);
        }
    }

    /// <summary>
    /// Matemática pura da câmera teleobjetiva isométrica semi-realista (FOV 25°, inclinação 40°, yaw 45° + passos de 90° em Q/E,
    /// zoom, amortecimento exponencial, trauma/shake) e cálculo de altura de recorte (cutaway) das paredes externas e internas.
    /// Zero dependência de UnityEngine.
    /// </summary>
    public static class IsometricCameraAndCutawayRules
    {
        // Enquadramento teleobjetivo canônico
        public const float DefaultFovDegrees = 25.0f;
        public const float MinFovDegrees = 22.0f;
        public const float MaxFovDegrees = 28.0f;

        public const float DefaultPitchDegrees = 40.0f;
        public const float MinPitchDegrees = 35.0f;
        public const float MaxPitchDegrees = 55.0f;

        public const float DefaultBaseYawDegrees = 45.0f;
        public const float YawStepDegrees = 90.0f;
        public const int YawQuadrantCount = 4;

        public const float MinBoomDistanceMeters = 8.0f;
        public const float MaxBoomDistanceMeters = 48.0f;
        public const float DefaultBoomDistanceMeters = 32.0f;
        public const float DefaultFocusHeightMeters = 1.10f;

        // Suavização e trauma
        public const float DefaultPanSharpness = 12.0f;
        public const float DefaultYawSharpness = 10.5f;
        public const float DefaultZoomSharpness = 11.0f;
        public const float DefaultTraumaDecayPerSec = 1.40f;
        public const float MaxShakePlanarMeters = 0.48f;
        public const float MaxShakePitchDegrees = 0.85f;
        public const float MaxShakeRollDegrees = 1.25f;

        // Alturas e corredores de oclusão do Cutaway de maquete
        public const float DefaultFullWallHeightMeters = 3.40f;
        public const float DefaultCutawayHeightMeters = 0.45f;
        public const float DefaultCutawaySpeedMetersPerSec = 12.5f;
        public const float DefaultInteriorOcclusionDepthMeters = 8.50f;
        public const float DefaultActorCorridorRadiusMeters = 2.15f;
        public const float ExteriorFacingDotThreshold = -0.15f;

        /// <summary>
        /// Normaliza o índice discreto de quadrante de rotação (0..3) ao girar com Q (-1) ou E (+1).
        /// </summary>
        public static int StepYawQuadrant(int currentQuadrant, int stepDelta)
        {
            int m = (currentQuadrant + stepDelta) % YawQuadrantCount;
            return m < 0 ? m + YawQuadrantCount : m;
        }

        /// <summary>
        /// Converte o quadrante discreto (0..3) no yaw alvo em graus [0..360): 45°, 135°, 225°, 315°.
        /// </summary>
        public static float GetTargetYawDegrees(int quadrantIndex, float baseYawDegrees = DefaultBaseYawDegrees)
        {
            int q = StepYawQuadrant(quadrantIndex, 0);
            return NormalizeAngle360(baseYawDegrees + q * YawStepDegrees);
        }

        public static float NormalizeAngle360(float degrees)
        {
            if (float.IsNaN(degrees) || float.IsInfinity(degrees))
                return DefaultBaseYawDegrees;
            float a = degrees % 360f;
            return a < 0f ? a + 360f : a;
        }

        /// <summary>
        /// Menor diferença angular com sinal [-180..+180] de <paramref name="fromDeg"/> até <paramref name="toDeg"/>.
        /// </summary>
        public static float ShortestAngleDeltaDeg(float fromDeg, float toDeg) =>
            TacticalPrimitives.WrapAngleSignedDeg(toDeg - fromDeg);

        /// <summary>
        /// Amortecimento exponencial independente de framerate para escalares.
        /// </summary>
        public static float DampScalar(float current, float target, float sharpness, float dt)
        {
            if (!float.IsFinite(current))
                return float.IsFinite(target) ? target : 0f;
            if (!float.IsFinite(target))
                return current;
            if (dt <= 0f || sharpness <= 0f)
                return current;

            float factor = 1f - MathF.Exp(-sharpness * dt);
            return current + (target - current) * TacticalPrimitives.Clamp01(factor);
        }

        /// <summary>
        /// Amortecimento exponencial independente de framerate para pontos 2D no plano XZ.
        /// </summary>
        public static Vec2 DampVec2(Vec2 current, Vec2 target, float sharpness, float dt)
        {
            if (!current.IsFinite)
                return target.IsFinite ? target : Vec2.Zero;
            if (!target.IsFinite)
                return current;
            if (dt <= 0f || sharpness <= 0f)
                return current;

            float factor = TacticalPrimitives.Clamp01(1f - MathF.Exp(-sharpness * dt));
            return new Vec2(
                current.X + (target.X - current.X) * factor,
                current.Z + (target.Z - current.Z) * factor);
        }

        /// <summary>
        /// Amortecimento exponencial angular pelo menor caminho (sem pulo em 0°/360°).
        /// </summary>
        public static float DampAngleDeg(float currentDeg, float targetDeg, float sharpness, float dt)
        {
            if (dt <= 0f || sharpness <= 0f)
                return NormalizeAngle360(currentDeg);

            float delta = ShortestAngleDeltaDeg(currentDeg, targetDeg);
            float factor = TacticalPrimitives.Clamp01(1f - MathF.Exp(-sharpness * dt));
            return NormalizeAngle360(currentDeg + delta * factor);
        }

        /// <summary>
        /// Calcula os vetores ortonormais no plano XZ (convenção Unity: yaw 0° = +Z, yaw 90° = +X)
        /// para movimentação WASD e cálculo de oclusão de paredes.
        /// </summary>
        public static void ComputeCameraPlanarBasis(float yawDegrees, out Vec2 rightXZ, out Vec2 forwardXZ)
        {
            float rad = NormalizeAngle360(yawDegrees) * (MathF.PI / 180f);
            float sin = MathF.Sin(rad);
            float cos = MathF.Cos(rad);
            forwardXZ = new Vec2(sin, cos).Normalized();
            rightXZ = new Vec2(cos, -sin).Normalized();
        }

        /// <summary>
        /// Converte Zoom01 [0 = mais próximo/detalhe CQB, 1 = mais aberto/visão estratégica do quarteirão]
        /// em distância real do braço teleobjetivo em metros.
        /// </summary>
        public static float Zoom01ToBoomDistance(
            float zoom01,
            float minDistance = MinBoomDistanceMeters,
            float maxDistance = MaxBoomDistanceMeters)
        {
            float lo = Math.Max(4f, Math.Min(minDistance, maxDistance));
            float hi = Math.Max(lo + 0.5f, Math.Max(minDistance, maxDistance));
            return lo + (hi - lo) * TacticalPrimitives.Clamp01(zoom01);
        }

        /// <summary>
        /// Calcula velocidade de pan por borda de tela (Edge Pan) em [-1..+1] por eixo da tela.
        /// </summary>
        public static Vec2 ComputeScreenEdgePanInput(
            float mouseX,
            float mouseY,
            float screenWidth,
            float screenHeight,
            float edgeThicknessPixels = 20f)
        {
            if (screenWidth <= 1f || screenHeight <= 1f || edgeThicknessPixels <= 0f)
                return Vec2.Zero;
            if (mouseX < 0f || mouseX > screenWidth || mouseY < 0f || mouseY > screenHeight)
                return Vec2.Zero;

            float ix = 0f;
            if (mouseX < edgeThicknessPixels)
                ix = -TacticalPrimitives.Clamp01(1f - mouseX / edgeThicknessPixels);
            else if (mouseX > screenWidth - edgeThicknessPixels)
                ix = TacticalPrimitives.Clamp01(1f - (screenWidth - mouseX) / edgeThicknessPixels);

            float iz = 0f;
            if (mouseY < edgeThicknessPixels)
                iz = -TacticalPrimitives.Clamp01(1f - mouseY / edgeThicknessPixels);
            else if (mouseY > screenHeight - edgeThicknessPixels)
                iz = TacticalPrimitives.Clamp01(1f - (screenHeight - mouseY) / edgeThicknessPixels);

            return new Vec2(ix, iz);
        }

        /// <summary>
        /// Calcula o centroide tático dos assaltantes ativos para o atalho Espaço (Focar Esquadrão).
        /// </summary>
        public static bool TryComputeSquadCentroid(ReadOnlySpan<Vec2> activeRobberPositions, out Vec2 centroid)
        {
            centroid = Vec2.Zero;
            int validCount = 0;
            float sumX = 0f;
            float sumZ = 0f;

            for (int i = 0; i < activeRobberPositions.Length; i++)
            {
                Vec2 p = activeRobberPositions[i];
                if (!p.IsFinite)
                    continue;
                sumX += p.X;
                sumZ += p.Z;
                validCount++;
            }

            if (validCount == 0)
                return false;

            centroid = new Vec2(sumX / validCount, sumZ / validCount);
            return true;
        }

        /// <summary>
        /// Resolve o ponto de foco para os atalhos numéricos 1..5 (1..4 = Assaltantes do esquadrão, 5 = Van Física do Piloto).
        /// </summary>
        public static bool TryResolveHotkeyFocusSlot(
            int slotNumber1To5,
            ReadOnlySpan<Vec2> robberPositions,
            Vec2 pilotVanPosition,
            out Vec2 targetFocus)
        {
            targetFocus = Vec2.Zero;
            if (slotNumber1To5 >= 1 && slotNumber1To5 <= 4)
            {
                int idx = slotNumber1To5 - 1;
                if (idx < robberPositions.Length && robberPositions[idx].IsFinite)
                {
                    targetFocus = robberPositions[idx];
                    return true;
                }
                return false;
            }

            if (slotNumber1To5 == 5 && pilotVanPosition.IsFinite)
            {
                targetFocus = pilotVanPosition;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Adiciona trauma de câmera [0..1] (ex.: rajada pesada = 0.18, escopeta/porta = 0.35, explosão/C4 = 0.75).
        /// </summary>
        public static void AddTrauma(ref CameraTraumaState state, float amount01)
        {
            if (!float.IsFinite(amount01) || amount01 <= 0f)
                return;
            state.Trauma01 = TacticalPrimitives.Clamp01(state.Trauma01 + amount01);
        }

        /// <summary>
        /// Avança o decaimento do trauma e amostra deslocamento harmônico suave (queda quadrática trauma²).
        /// </summary>
        public static CameraShakeSample StepTraumaAndSample(
            ref CameraTraumaState state,
            float dt,
            float decayPerSec = DefaultTraumaDecayPerSec)
        {
            if (dt > 0f && float.IsFinite(dt))
            {
                state.PhaseTimeSeconds += dt;
                state.Trauma01 = Math.Max(0f, state.Trauma01 - Math.Max(0.05f, decayPerSec) * dt);
            }

            float shake = state.ShakeIntensity01;
            if (shake <= 1e-5f)
                return CameraShakeSample.Zero;

            float seedPhase = (state.Seed & 0xFFFFu) * 0.0017f;
            float t = state.PhaseTimeSeconds * 23.0f + seedPhase;

            float nx = MathF.Sin(t * 1.13f) * 0.65f + MathF.Sin(t * 2.41f + 1.7f) * 0.35f;
            float nz = MathF.Cos(t * 1.37f + 0.8f) * 0.65f + MathF.Sin(t * 2.89f + 2.3f) * 0.35f;
            float np = MathF.Sin(t * 1.79f + 0.4f);
            float nr = MathF.Cos(t * 2.07f + 1.1f);

            return new CameraShakeSample(
                planarOffsetXZ: new Vec2(nx * MaxShakePlanarMeters * shake, nz * MaxShakePlanarMeters * shake),
                pitchOffsetDeg: np * MaxShakePitchDegrees * shake,
                rollOffsetDeg: nr * MaxShakeRollDegrees * shake);
        }

        /// <summary>
        /// Constrói a pose 3D exata da câmera teleobjetiva isométrica apontando diretamente para o ponto de foco.
        /// </summary>
        public static IsometricCameraPose ComputeCameraPose(
            Vec2 focusPointXZ,
            RectXZ focusBounds,
            float yawDegrees = DefaultBaseYawDegrees,
            float pitchDegrees = DefaultPitchDegrees,
            float fovDegrees = DefaultFovDegrees,
            float boomDistanceMeters = DefaultBoomDistanceMeters,
            float focusHeightY = DefaultFocusHeightMeters,
            CameraShakeSample shake = default)
        {
            Vec2 clampedFocus = focusBounds.Clamp(focusPointXZ.IsFinite ? focusPointXZ : focusBounds.Center);
            ComputeCameraPlanarBasis(yawDegrees, out Vec2 rightXZ, out Vec2 forwardXZ);

            Vec2 shakenFocus = clampedFocus
                + rightXZ * shake.PlanarOffsetXZ.X
                + forwardXZ * shake.PlanarOffsetXZ.Z;

            float clampedPitch = TacticalPrimitives.Clamp(pitchDegrees + shake.PitchOffsetDeg, MinPitchDegrees, MaxPitchDegrees);
            float clampedFov = TacticalPrimitives.Clamp(fovDegrees, MinFovDegrees, MaxFovDegrees);
            float clampedDist = TacticalPrimitives.Clamp(boomDistanceMeters, MinBoomDistanceMeters, MaxBoomDistanceMeters);
            float normYaw = NormalizeAngle360(yawDegrees);

            float pitchRad = clampedPitch * (MathF.PI / 180f);
            float yawRad = normYaw * (MathF.PI / 180f);

            float cosPitch = MathF.Cos(pitchRad);
            float sinPitch = MathF.Sin(pitchRad);

            float lookDirX = MathF.Sin(yawRad) * cosPitch;
            float lookDirY = -sinPitch;
            float lookDirZ = MathF.Cos(yawRad) * cosPitch;

            float camX = shakenFocus.X - lookDirX * clampedDist;
            float camY = focusHeightY - lookDirY * clampedDist;
            float camZ = shakenFocus.Z - lookDirZ * clampedDist;

            return new IsometricCameraPose(
                focusPointXZ: clampedFocus,
                focusHeightY: focusHeightY,
                cameraPosX: camX,
                cameraPosY: camY,
                cameraPosZ: camZ,
                pitchDegrees: clampedPitch,
                yawDegrees: normYaw,
                rollDegrees: shake.RollOffsetDeg,
                fovDegrees: clampedFov,
                boomDistanceMeters: clampedDist);
        }

        /// <summary>
        /// Decide de forma pura e determinística a altura alvo de uma parede (externa ou interna) sob a visão atual:
        /// - Paredes externas voltadas para o lado da câmera descem para <see cref="CutawayWallDescriptor.CutBaseboardHeightMeters"/> (~0.45m);
        /// - Paredes externas de fundo (opostas à câmera) permanecem altas (~3.40m) compondo a maquete semi-realista;
        /// - Paredes internas descem para ~0.45m sempre que ficarem entre a câmera e qualquer ator prioritário
        ///   (assaltantes, reféns/civis visíveis, policiais/guardas visíveis) ou o ponto central de foco.
        /// </summary>
        public static float ComputeTargetWallHeight(
            in CutawayWallDescriptor wall,
            float cameraYawDegrees,
            Vec2 cameraFocusXZ,
            ReadOnlySpan<Vec2> priorityActorPositions,
            float occlusionDepthMeters = DefaultInteriorOcclusionDepthMeters,
            float actorCorridorRadiusMeters = DefaultActorCorridorRadiusMeters)
        {
            if (wall.NeverCut)
                return wall.FullHeightMeters;

            ComputeCameraPlanarBasis(cameraYawDegrees, out _, out Vec2 camForwardXZ);

            if (wall.IsExteriorWall && wall.OutwardNormal.LengthSq > 0.25f)
            {
                // Se a normal externa aponta contra o vetor de visão da câmera, é uma fachada frontal que obstrui o interior.
                float facingDot = Vec2.Dot(wall.OutwardNormal, camForwardXZ);
                if (facingDot <= ExteriorFacingDotThreshold)
                    return wall.CutBaseboardHeightMeters;

                // Mesmo numa lateral rasante, se houver um ator logo atrás dela, corta para não esconder ninguém.
                if (DoesWallOccludeAnyPoint(in wall, camForwardXZ, priorityActorPositions, occlusionDepthMeters * 0.65f, actorCorridorRadiusMeters))
                    return wall.CutBaseboardHeightMeters;

                return wall.FullHeightMeters;
            }

            // Parede divisória interna: corta se obstruir qualquer assaltante/refém/policial visível ou o foco tático.
            if (DoesWallOccludePoint(in wall, camForwardXZ, cameraFocusXZ, occlusionDepthMeters * 0.75f, actorCorridorRadiusMeters * 1.15f))
                return wall.CutBaseboardHeightMeters;

            if (DoesWallOccludeAnyPoint(in wall, camForwardXZ, priorityActorPositions, occlusionDepthMeters, actorCorridorRadiusMeters))
                return wall.CutBaseboardHeightMeters;

            return wall.FullHeightMeters;
        }

        public static bool DoesWallOccludeAnyPoint(
            in CutawayWallDescriptor wall,
            Vec2 camForwardXZ,
            ReadOnlySpan<Vec2> points,
            float occlusionDepthMeters,
            float corridorRadiusMeters)
        {
            for (int i = 0; i < points.Length; i++)
            {
                if (DoesWallOccludePoint(in wall, camForwardXZ, points[i], occlusionDepthMeters, corridorRadiusMeters))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Verifica se o segmento de parede fica no corredor de visão entre a câmera e o ponto <paramref name="subjectPos"/>.
        /// </summary>
        public static bool DoesWallOccludePoint(
            in CutawayWallDescriptor wall,
            Vec2 camForwardXZ,
            Vec2 subjectPos,
            float occlusionDepthMeters,
            float corridorRadiusMeters)
        {
            if (!subjectPos.IsFinite)
                return false;

            Vec2 forward = camForwardXZ.NormalizedOrZero();
            if (forward.LengthSq <= 1e-6f)
                return false;

            float depth = Math.Max(1.0f, occlusionDepthMeters);
            float radius = Math.Max(0.4f, corridorRadiusMeters);

            // 1) Teste direto: raio no chão partindo do sujeito na direção da câmera cruza a parede.
            Vec2 towardsCameraEnd = subjectPos - forward * depth;
            if (TacticalPrimitives.TryIntersectSegments(subjectPos, towardsCameraEnd, wall.A, wall.B, out float t, out _, out _))
            {
                if (t >= 0f && t <= 1f)
                    return true;
            }

            // 2) Teste de proximidade oblíqua: sujeito encostado imediatamente atrás da parede na direção da câmera.
            Vec2 closest = wall.ClosestPoint(subjectPos);
            Vec2 wallToSubject = subjectPos - closest;
            float dist = wallToSubject.Length;
            if (dist <= radius)
            {
                float depthAlongView = Vec2.Dot(wallToSubject, forward);
                if (depthAlongView >= -0.35f)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Padrão universal de distância inicial da câmera isométrica (FOV 25°, Pitch 40°) para enquadrar
        /// quase todo o cômodo na tela sem excesso de zoom-in — escalando automaticamente para o Porão 8×6,
        /// Reforma 10×8 e todas as futuras casas/lofts!
        /// </summary>
        public static float ComputeIdealRoomBoomMeters(int roomWidth, int roomDepth, float marginFactor = 0.96f)
        {
            float w = Math.Max(4, roomWidth);
            float d = Math.Max(4, roomDepth);
            float diagonal = MathF.Sqrt(w * w + d * d);
            float projectedHeight = diagonal * 0.65f + 2.3f;
            float halfFovRad = (DefaultFovDegrees * 0.5f) * (MathF.PI / 180f);
            float idealBoom = (projectedHeight * 0.5f / MathF.Tan(halfFovRad)) * Math.Clamp(marginFactor, 0.75f, 1.35f);
            return Math.Clamp(idealBoom, 14.5f, 34.0f);
        }

        /// <summary>
        /// Interpola suavemente a altura atual da parede rumo à altura alvo (transição limpa de maquete).
        /// </summary>
        public static float StepCutawayHeight(
            float currentHeight,
            float targetHeight,
            float dt,
            float speedMetersPerSec = DefaultCutawaySpeedMetersPerSec)
        {
            if (!float.IsFinite(currentHeight))
                return targetHeight;
            if (dt <= 0f || speedMetersPerSec <= 0f)
                return currentHeight;

            float maxDelta = speedMetersPerSec * dt;
            float diff = targetHeight - currentHeight;
            if (MathF.Abs(diff) <= maxDelta)
                return targetHeight;

            return currentHeight + MathF.Sign(diff) * maxDelta;
        }
    }
}
