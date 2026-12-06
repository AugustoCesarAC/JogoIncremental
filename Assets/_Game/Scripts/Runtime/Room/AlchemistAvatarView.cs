using System;
using UnityEngine;

namespace JogoIncremental
{
    public enum AvatarWorkPose : byte
    {
        None = 0,
        CrouchingLowPot = 1,
        StandingBench = 2,
        SittingSofa = 3,
        SleepingBed = 4,
        EatingFridge = 5,
        VibingRadio = 6,
        IdleLookAround = 7,
    }

    /// <summary>
    /// Boneco 3D estilizado do Alquimista (e do Operador Botânico) no cômodo isométrico:
    /// caminha suavemente até a célula frontal do móvel clicado, gira para encarar a estação,
    /// agacha/inclina o tronco e mexe as duas mãos em sincronia enquanto o jogador opera o Modal 3D!
    /// </summary>
    public sealed class AlchemistAvatarView : MonoBehaviour
    {
        Transform _visualRoot;
        Transform _torso;
        Transform _head;
        Transform _leftHand;
        Transform _rightHand;
        Transform _leftLeg;
        Transform _rightLeg;
        bool _usesBlenderRig;
        Vector3 _headRestPos;
        Vector3 _torsoRestPos;

        Vector3 _targetWorldPos;
        Vector3 _lookTargetWorldPos;
        bool _hasMoveTarget;
        AvatarWorkPose _desiredPose;
        Action _onReachedCallback;

        float _moveSpeedMetersPerSec = 3.4f;
        float _needsSpeedMultiplier = 1.0f;
        float _animPhase;
        float _actionPulse01;

        public bool IsMoving => _hasMoveTarget;
        public AvatarWorkPose CurrentPose => _hasMoveTarget ? AvatarWorkPose.None : _desiredPose;

        public bool IsOperatorHelper { get; private set; }
        public int OperatorSlotIndex { get; private set; }

        public void BuildVisuals(bool isOperatorHelper, int operatorSlotIndex = 0)
        {
            IsOperatorHelper = isOperatorHelper;
            OperatorSlotIndex = operatorSlotIndex;
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                if (Application.isPlaying)
                    Destroy(transform.GetChild(i).gameObject);
                else
                    DestroyImmediate(transform.GetChild(i).gameObject);
            }

            Color coatColor = isOperatorHelper
                ? (operatorSlotIndex == 0 ? new Color(0.24f, 0.48f, 0.36f) : new Color(0.24f, 0.38f, 0.56f))
                : new Color(0.26f, 0.24f, 0.34f);  // Moletom noturno roxo-acinzentado do Alquimista
            Color beanieColor = isOperatorHelper
                ? (operatorSlotIndex == 0 ? new Color(0.85f, 0.68f, 0.26f) : new Color(0.32f, 0.80f, 0.74f))
                : new Color(0.78f, 0.34f, 0.24f);  // Gorro terracota Lo-Fi do Jogador
            Color skinColor = new Color(0.88f, 0.73f, 0.60f);

            Material coatMat = LoFiMaterialPalette.GetLit(isOperatorHelper ? ("OpCoat_" + operatorSlotIndex) : "PlayerCoat", coatColor, 0.22f);
            Material hatMat = LoFiMaterialPalette.GetLit(isOperatorHelper ? ("OpHat_" + operatorSlotIndex) : "PlayerHat", beanieColor, 0.20f);
            Material skinMat = LoFiMaterialPalette.GetLit("AvatarSkin", skinColor, 0.30f);
            Material shadowMat = LoFiMaterialPalette.GetLit("AvatarShadow", new Color(0.06f, 0.06f, 0.08f), 0.05f);

            _visualRoot = new GameObject("VisualRoot").transform;
            _visualRoot.SetParent(transform, false);

            // Sombra de contato no piso para ancorar o boneco na matriz
            LoFiMaterialPalette.CreateStyledPrimitive(
                PrimitiveType.Cylinder, "ContactShadow", transform,
                new Vector3(0f, 0.015f, 0f), new Vector3(0.52f, 0.01f, 0.52f), shadowMat);

            // Tenta carregar modelo Blender 4.5 (AvatarAlquimista_LoFi.fbx) em Resources/Art/Models/
            GameObject blenderAvatarPrefab = Resources.Load<GameObject>("Art/Models/AvatarAlquimista_LoFi");
            bool loadedBlender = false;
            if (blenderAvatarPrefab != null)
            {
                GameObject inst = Instantiate(blenderAvatarPrefab, _visualRoot, false);
                inst.name = "BlenderAvatarMesh";
                Transform tTorso = FindDeepChild(inst.transform, "Torso");
                Transform tHead = FindDeepChild(inst.transform, "Head");
                Transform tLeft = FindDeepChild(inst.transform, "LeftArm");
                Transform tRight = FindDeepChild(inst.transform, "RightArm");
                Transform tLeftLeg = FindDeepChild(inst.transform, "LeftLeg");
                Transform tRightLeg = FindDeepChild(inst.transform, "RightLeg");
                if (tTorso != null && tHead != null && tLeft != null && tRight != null)
                {
                    _torso = tTorso;
                    _head = tHead;
                    _leftHand = tLeft;
                    _rightHand = tRight;
                    _leftLeg = tLeftLeg;
                    _rightLeg = tRightLeg;
                    _headRestPos = _head.localPosition;
                    _torsoRestPos = _torso.localPosition;
                    _usesBlenderRig = true;
                    loadedBlender = true;

                    // Diferencia visualmente Operadores (verde botânico / azul-noite + gorro mostarda/ciano) do Jogador!
                    if (isOperatorHelper)
                    {
                        Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
                        for (int r = 0; r < rends.Length; r++)
                        {
                            Material[] mats = rends[r].sharedMaterials;
                            bool changed = false;
                            for (int m = 0; m < mats.Length; m++)
                            {
                                if (mats[m] == null) continue;
                                string mn = mats[m].name;
                                if (mn.IndexOf("ClothHoodie", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    mats[m] = coatMat;
                                    changed = true;
                                }
                                else if (mn.IndexOf("Beanie", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    mats[m] = hatMat;
                                    changed = true;
                                }
                            }
                            if (changed)
                                rends[r].sharedMaterials = mats;
                        }
                    }
                }
                else
                {
                    Destroy(inst);
                }
            }

            if (!loadedBlender)
            {
                _usesBlenderRig = false;
                _leftLeg = null;
                _rightLeg = null;
                _torso = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Capsule, "Torso", _visualRoot,
                    new Vector3(0f, 0.58f, 0f), new Vector3(0.42f, 0.44f, 0.34f), coatMat).transform;

                _head = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "Head", _visualRoot,
                    new Vector3(0f, 1.16f, 0f), new Vector3(0.34f, 0.34f, 0.34f), skinMat).transform;

                // Gorro / Boné Lo-Fi
                LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "Beanie", _head,
                    new Vector3(0f, 0.18f, -0.04f), new Vector3(1.06f, 0.72f, 1.08f), hatMat);

                // Duas mãos flutuantes expressivas
                _leftHand = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "LeftHand", _visualRoot,
                    new Vector3(-0.26f, 0.62f, 0.16f), new Vector3(0.14f, 0.14f, 0.14f), skinMat).transform;

                _rightHand = LoFiMaterialPalette.CreateStyledPrimitive(
                    PrimitiveType.Sphere, "RightHand", _visualRoot,
                    new Vector3(0.26f, 0.62f, 0.16f), new Vector3(0.14f, 0.14f, 0.14f), skinMat).transform;
            }

            // Collider clicável nos Operadores para abrir o Chat ("O que está travando o turno?")!
            if (isOperatorHelper && !TryGetComponent(out CapsuleCollider _))
            {
                var cap = gameObject.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 0.72f, 0f);
                cap.radius = 0.32f;
                cap.height = 1.44f;
            }

            _targetWorldPos = transform.position;
            _lookTargetWorldPos = transform.position + Vector3.forward;
        }

        static Transform FindDeepChild(Transform root, string exactName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, exactName, StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeepChild(root.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }

        public void SetSpeedBoost(bool radioBoostActive, float needsMultiplier = 1.0f)
        {
            _needsSpeedMultiplier = Mathf.Clamp(needsMultiplier, 0.65f, 1.35f);
            _moveSpeedMetersPerSec = (radioBoostActive ? 4.35f : 3.45f) * _needsSpeedMultiplier;
        }

        public void CommandWalkAndWork(
            Vector3 interactionWorldPos,
            Vector3 stationWorldPos,
            AvatarWorkPose workPose,
            Action onReached = null)
        {
            _targetWorldPos = new Vector3(interactionWorldPos.x, 0f, interactionWorldPos.z);
            _lookTargetWorldPos = new Vector3(stationWorldPos.x, 0f, stationWorldPos.z);
            _desiredPose = workPose;
            _onReachedCallback = onReached;

            float dist = Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), _targetWorldPos);
            if (dist <= 0.08f)
            {
                transform.position = _targetWorldPos;
                _hasMoveTarget = false;
                SnapFacing(_lookTargetWorldPos);
                Action cb = _onReachedCallback;
                _onReachedCallback = null;
                cb?.Invoke();
            }
            else
            {
                _hasMoveTarget = true;
            }
        }

        public void ClearWorkPose()
        {
            _desiredPose = AvatarWorkPose.None;
        }

        /// <summary>
        /// Dispara um pequeno impulso nas mãos do boneco lá no cômodo sempre que o jogador corta/despeja/fecha no Modal!
        /// </summary>
        public void PulseHandsFromModalAction()
        {
            _actionPulse01 = 1.0f;
        }

        void Update()
        {
            if (_visualRoot == null)
                return;

            float dt = Time.deltaTime;
            _animPhase += dt * (_hasMoveTarget ? 11.5f : 6.2f);
            _actionPulse01 = Mathf.MoveTowards(_actionPulse01, 0f, dt * 3.5f);

            if (_hasMoveTarget)
            {
                Vector3 pos = transform.position;
                Vector3 toTarget = _targetWorldPos - pos;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (dist <= 0.05f)
                {
                    transform.position = _targetWorldPos;
                    _hasMoveTarget = false;
                    SnapFacing(_lookTargetWorldPos);
                    Action cb = _onReachedCallback;
                    _onReachedCallback = null;
                    cb?.Invoke();
                }
                else
                {
                    Vector3 stepDir = toTarget / dist;
                    transform.position = Vector3.MoveTowards(pos, _targetWorldPos, _moveSpeedMetersPerSec * dt);
                    Quaternion wantedRot = Quaternion.LookRotation(stepDir, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, wantedRot, 14f * dt);
                }
            }
            else
            {
                Vector3 lookDir = _lookTargetWorldPos - transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    Quaternion wantedRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, wantedRot, 12f * dt);
                }
            }

            AnimateBodyParts(dt);
        }

        void SnapFacing(Vector3 worldLookPoint)
        {
            Vector3 dir = worldLookPoint - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        void AnimateBodyParts(float dt)
        {
            float lerpT = Mathf.Clamp01(dt * 12f);

            if (_usesBlenderRig)
            {
                AnimateBlenderRigParts(lerpT);
                return;
            }

            if (_hasMoveTarget)
            {
                float bob = Mathf.Abs(Mathf.Sin(_animPhase)) * 0.07f;
                float swing = Mathf.Sin(_animPhase) * 0.16f;
                _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, bob, 0f), lerpT);
                _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.Euler(8f, 0f, 0f), lerpT);
                _leftHand.localPosition = Vector3.Lerp(_leftHand.localPosition, new Vector3(-0.26f, 0.60f, 0.12f + swing), lerpT);
                _rightHand.localPosition = Vector3.Lerp(_rightHand.localPosition, new Vector3(0.26f, 0.60f, 0.12f - swing), lerpT);
                return;
            }

            float pulse = _actionPulse01 * 0.09f;

            switch (_desiredPose)
            {
                case AvatarWorkPose.CrouchingLowPot:
                {
                    // Agacha perto do vaso e mexe as duas mãos alternadas sobre a terra/planta!
                    float workL = Mathf.Sin(_animPhase * 1.4f) * 0.08f + pulse;
                    float workR = Mathf.Cos(_animPhase * 1.4f) * 0.08f + pulse;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, -0.22f, 0.06f), lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.Euler(26f, 0f, 0f), lerpT);
                    _head.localPosition = Vector3.Lerp(_head.localPosition, new Vector3(0f, 1.06f, 0.14f), lerpT);
                    _leftHand.localPosition = Vector3.Lerp(_leftHand.localPosition, new Vector3(-0.16f, 0.56f + workL, 0.42f + workR * 0.5f), lerpT);
                    _rightHand.localPosition = Vector3.Lerp(_rightHand.localPosition, new Vector3(0.16f, 0.56f - workL, 0.42f - workR * 0.5f), lerpT);
                    break;
                }

                case AvatarWorkPose.StandingBench:
                {
                    // Em pé inclinado na bancada/varal mexendo as mãos na altura do tampo!
                    float workL = Mathf.Sin(_animPhase * 1.6f) * 0.07f + pulse;
                    float workR = Mathf.Cos(_animPhase * 1.5f) * 0.07f + pulse;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, Vector3.zero, lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.identity, lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.Euler(14f, 0f, 0f), lerpT);
                    _head.localPosition = Vector3.Lerp(_head.localPosition, new Vector3(0f, 1.14f, 0.08f), lerpT);
                    _leftHand.localPosition = Vector3.Lerp(_leftHand.localPosition, new Vector3(-0.18f, 0.76f + pulse, 0.38f + workL), lerpT);
                    _rightHand.localPosition = Vector3.Lerp(_rightHand.localPosition, new Vector3(0.18f, 0.76f + pulse, 0.38f + workR), lerpT);
                    break;
                }

                case AvatarWorkPose.SittingSofa:
                {
                    // Sentado relaxado no sofá curtindo a TV!
                    float sway = Mathf.Sin(_animPhase * 0.55f) * 0.03f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, -0.24f, -0.08f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.identity, lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.Euler(-10f, 0f, sway * 45f), lerpT);
                    _head.localPosition = Vector3.Lerp(_head.localPosition, new Vector3(sway, 1.10f, -0.05f), lerpT);
                    _leftHand.localPosition = Vector3.Lerp(_leftHand.localPosition, new Vector3(-0.28f, 0.56f, 0.16f), lerpT);
                    _rightHand.localPosition = Vector3.Lerp(_rightHand.localPosition, new Vector3(0.28f, 0.56f, 0.16f), lerpT);
                    break;
                }

                case AvatarWorkPose.SleepingBed:
                {
                    // Deitado de costas sobre o colchão com a cabeça apoiada no travesseiro (-X)!
                    float breath = Mathf.Sin(_animPhase * 0.45f) * 0.020f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0.42f, 0.62f + breath, 0.92f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.Euler(-84f, 114f, 0f), lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                    _head.localPosition = Vector3.Lerp(_head.localPosition, new Vector3(0f, 1.14f, 0f), lerpT);
                    _leftHand.localPosition = Vector3.Lerp(_leftHand.localPosition, new Vector3(-0.20f, 0.64f, 0.12f), lerpT);
                    _rightHand.localPosition = Vector3.Lerp(_rightHand.localPosition, new Vector3(0.20f, 0.64f, 0.12f), lerpT);
                    break;
                }

                case AvatarWorkPose.EatingFridge:
                {
                    // Lanchando na frente da geladeira (mão direita levando comida à boca!)
                    float chew = Mathf.Abs(Mathf.Sin(_animPhase * 1.15f)) * 0.22f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, Vector3.zero, lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.identity, lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.Euler(4f, 0f, 0f), lerpT);
                    _head.localPosition = Vector3.Lerp(_head.localPosition, new Vector3(0f, 1.16f, 0.02f), lerpT);
                    _leftHand.localPosition = Vector3.Lerp(_leftHand.localPosition, new Vector3(-0.24f, 0.66f, 0.18f), lerpT);
                    _rightHand.localPosition = Vector3.Lerp(_rightHand.localPosition, new Vector3(0.10f, 0.78f + chew, 0.24f), lerpT);
                    break;
                }

                case AvatarWorkPose.VibingRadio:
                {
                    // Balançando cabeça e mãos no beat do Rádio Lo-Fi!
                    float beat = Mathf.Abs(Mathf.Sin(_animPhase * 1.1f)) * 0.08f;
                    float sway = Mathf.Sin(_animPhase * 0.55f) * 8f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, beat * 0.5f, 0f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.identity, lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.Euler(0f, sway, sway * 0.5f), lerpT);
                    _head.localPosition = Vector3.Lerp(_head.localPosition, new Vector3(0f, 1.14f - beat * 0.4f, 0.03f), lerpT);
                    _leftHand.localPosition = Vector3.Lerp(_leftHand.localPosition, new Vector3(-0.26f, 0.66f + beat, 0.20f), lerpT);
                    _rightHand.localPosition = Vector3.Lerp(_rightHand.localPosition, new Vector3(0.26f, 0.66f + beat, 0.20f), lerpT);
                    break;
                }

                case AvatarWorkPose.IdleLookAround:
                {
                    // Alongando os braços / observando a chuva pela janela
                    float stretch = (Mathf.Sin(_animPhase * 0.42f) + 1f) * 0.5f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, stretch * 0.04f, 0f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.identity, lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.Euler(-4f * stretch, Mathf.Sin(_animPhase * 0.3f) * 14f, 0f), lerpT);
                    _head.localPosition = Vector3.Lerp(_head.localPosition, new Vector3(0f, 1.17f, 0f), lerpT);
                    _leftHand.localPosition = Vector3.Lerp(_leftHand.localPosition, new Vector3(-0.30f, 0.72f + stretch * 0.34f, 0.10f), lerpT);
                    _rightHand.localPosition = Vector3.Lerp(_rightHand.localPosition, new Vector3(0.30f, 0.72f + stretch * 0.34f, 0.10f), lerpT);
                    break;
                }

                default:
                {
                    float breath = Mathf.Sin(_animPhase * 0.45f) * 0.02f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, breath, 0f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.identity, lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                    _head.localPosition = Vector3.Lerp(_head.localPosition, new Vector3(0f, 1.16f, 0f), lerpT);
                    _leftHand.localPosition = Vector3.Lerp(_leftHand.localPosition, new Vector3(-0.26f, 0.62f, 0.14f), lerpT);
                    _rightHand.localPosition = Vector3.Lerp(_rightHand.localPosition, new Vector3(0.26f, 0.62f, 0.14f), lerpT);
                    break;
                }
            }
        }

        /// <summary>
        /// Anima o rig articulado do Blender 4.5 (AvatarAlquimista_LoFi.fbx) preservando os pivôs exatos
        /// de pescoço, ombros e quadris — zero cabeça flutuando!
        /// </summary>
        void AnimateBlenderRigParts(float lerpT)
        {
            if (_head != null)
                _head.localPosition = Vector3.Lerp(_head.localPosition, _headRestPos, lerpT);
            if (_torso != null)
                _torso.localPosition = Vector3.Lerp(_torso.localPosition, _torsoRestPos, lerpT);

            if (_hasMoveTarget)
            {
                float bob = Mathf.Abs(Mathf.Sin(_animPhase)) * 0.045f;
                float swingDeg = Mathf.Sin(_animPhase) * 28f;
                _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, bob, 0f), lerpT);
                _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.Euler(6f, 0f, 0f), lerpT);
                _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.identity, lerpT);
                _leftHand.localRotation = Quaternion.Slerp(_leftHand.localRotation, Quaternion.Euler(swingDeg, 0f, 0f), lerpT);
                _rightHand.localRotation = Quaternion.Slerp(_rightHand.localRotation, Quaternion.Euler(-swingDeg, 0f, 0f), lerpT);
                if (_leftLeg != null) _leftLeg.localRotation = Quaternion.Slerp(_leftLeg.localRotation, Quaternion.Euler(-swingDeg * 0.85f, 0f, 0f), lerpT);
                if (_rightLeg != null) _rightLeg.localRotation = Quaternion.Slerp(_rightLeg.localRotation, Quaternion.Euler(swingDeg * 0.85f, 0f, 0f), lerpT);
                return;
            }

            float pulseDeg = _actionPulse01 * 18f;
            if (_leftLeg != null) _leftLeg.localRotation = Quaternion.Slerp(_leftLeg.localRotation, Quaternion.identity, lerpT);
            if (_rightLeg != null) _rightLeg.localRotation = Quaternion.Slerp(_rightLeg.localRotation, Quaternion.identity, lerpT);

            switch (_desiredPose)
            {
                case AvatarWorkPose.CrouchingLowPot:
                {
                    float workL = Mathf.Sin(_animPhase * 1.4f) * 14f + pulseDeg;
                    float workR = Mathf.Cos(_animPhase * 1.4f) * 14f + pulseDeg;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, -0.18f, 0.05f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.Euler(18f, 0f, 0f), lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(16f, 0f, 0f), lerpT);
                    _leftHand.localRotation = Quaternion.Slerp(_leftHand.localRotation, Quaternion.Euler(-58f - workL, 0f, -10f), lerpT);
                    _rightHand.localRotation = Quaternion.Slerp(_rightHand.localRotation, Quaternion.Euler(-58f - workR, 0f, 10f), lerpT);
                    break;
                }

                case AvatarWorkPose.StandingBench:
                {
                    float workL = Mathf.Sin(_animPhase * 1.6f) * 12f + pulseDeg;
                    float workR = Mathf.Cos(_animPhase * 1.5f) * 12f + pulseDeg;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, Vector3.zero, lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.Euler(8f, 0f, 0f), lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(10f, 0f, 0f), lerpT);
                    _leftHand.localRotation = Quaternion.Slerp(_leftHand.localRotation, Quaternion.Euler(-52f - workL, 0f, -8f), lerpT);
                    _rightHand.localRotation = Quaternion.Slerp(_rightHand.localRotation, Quaternion.Euler(-52f - workR, 0f, 8f), lerpT);
                    break;
                }

                case AvatarWorkPose.SittingSofa:
                {
                    float sway = Mathf.Sin(_animPhase * 0.55f) * 4f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, -0.22f, -0.06f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.Euler(-8f, 0f, sway), lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(4f, sway * 1.5f, 0f), lerpT);
                    _leftHand.localRotation = Quaternion.Slerp(_leftHand.localRotation, Quaternion.Euler(-18f, 0f, -8f), lerpT);
                    _rightHand.localRotation = Quaternion.Slerp(_rightHand.localRotation, Quaternion.Euler(-18f, 0f, 8f), lerpT);
                    if (_leftLeg != null) _leftLeg.localRotation = Quaternion.Slerp(_leftLeg.localRotation, Quaternion.Euler(-70f, 0f, 0f), lerpT);
                    if (_rightLeg != null) _rightLeg.localRotation = Quaternion.Slerp(_rightLeg.localRotation, Quaternion.Euler(-70f, 0f, 0f), lerpT);
                    break;
                }

                case AvatarWorkPose.SleepingBed:
                {
                    // Deitado de costas no centro do colchão (Cama_LoFi.fbx topo ~0.53m) com cabeça no travesseiro (-X)!
                    float breath = Mathf.Sin(_animPhase * 0.45f) * 0.016f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0.42f, 0.62f + breath, 0.92f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.Euler(-84f, 114f, 0f), lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.identity, lerpT);
                    _leftHand.localRotation = Quaternion.Slerp(_leftHand.localRotation, Quaternion.Euler(-10f, 0f, 0f), lerpT);
                    _rightHand.localRotation = Quaternion.Slerp(_rightHand.localRotation, Quaternion.Euler(-10f, 0f, 0f), lerpT);
                    break;
                }

                case AvatarWorkPose.EatingFridge:
                {
                    float chew = Mathf.Abs(Mathf.Sin(_animPhase * 1.15f)) * 42f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, Vector3.zero, lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.identity, lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(Mathf.Sin(_animPhase * 2.3f) * 5f, 0f, 0f), lerpT);
                    _leftHand.localRotation = Quaternion.Slerp(_leftHand.localRotation, Quaternion.Euler(-22f, 0f, 0f), lerpT);
                    _rightHand.localRotation = Quaternion.Slerp(_rightHand.localRotation, Quaternion.Euler(-65f - chew, 0f, 12f), lerpT);
                    break;
                }

                case AvatarWorkPose.VibingRadio:
                {
                    float beat = Mathf.Abs(Mathf.Sin(_animPhase * 1.1f));
                    float sway = Mathf.Sin(_animPhase * 0.55f) * 9f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, beat * 0.035f, 0f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.Euler(0f, sway, sway * 0.4f), lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(beat * 12f, 0f, 0f), lerpT);
                    _leftHand.localRotation = Quaternion.Slerp(_leftHand.localRotation, Quaternion.Euler(-30f - beat * 16f, 0f, -10f), lerpT);
                    _rightHand.localRotation = Quaternion.Slerp(_rightHand.localRotation, Quaternion.Euler(-30f - beat * 16f, 0f, 10f), lerpT);
                    break;
                }

                case AvatarWorkPose.IdleLookAround:
                {
                    float stretch = (Mathf.Sin(_animPhase * 0.42f) + 1f) * 0.5f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, stretch * 0.025f, 0f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.Euler(0f, Mathf.Sin(_animPhase * 0.3f) * 14f, 0f), lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(-6f * stretch, Mathf.Sin(_animPhase * 0.4f) * 16f, 0f), lerpT);
                    _leftHand.localRotation = Quaternion.Slerp(_leftHand.localRotation, Quaternion.Euler(-110f * stretch, 0f, -18f * stretch), lerpT);
                    _rightHand.localRotation = Quaternion.Slerp(_rightHand.localRotation, Quaternion.Euler(-110f * stretch, 0f, 18f * stretch), lerpT);
                    break;
                }

                default:
                {
                    float breath = Mathf.Sin(_animPhase * 0.45f) * 0.015f;
                    _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, new Vector3(0f, breath, 0f), lerpT);
                    _visualRoot.localRotation = Quaternion.Slerp(_visualRoot.localRotation, Quaternion.identity, lerpT);
                    _torso.localRotation = Quaternion.Slerp(_torso.localRotation, Quaternion.identity, lerpT);
                    _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.identity, lerpT);
                    _leftHand.localRotation = Quaternion.Slerp(_leftHand.localRotation, Quaternion.Euler(-6f, 0f, 0f), lerpT);
                    _rightHand.localRotation = Quaternion.Slerp(_rightHand.localRotation, Quaternion.Euler(-6f, 0f, 0f), lerpT);
                    break;
                }
            }
        }
    }
}
