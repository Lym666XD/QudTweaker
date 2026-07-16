using System;
using XRL.World.Anatomy;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudTweaker
{
    /// <summary>
    /// Reconciles vanilla, dynamically persistent BodyPart trees on the original
    /// player body. Lowering a count while the feature is enabled removes only
    /// QudTweaker-managed trees after their contents have been returned safely.
    /// </summary>
    internal static class PersistentBodyExpansion
    {
        public const string ManagerPrefix = "QudTweaker:BodyExpansion:v1:";

        private const string CompleteHeadManager = ManagerPrefix + "CompleteHead:Head";
        private const string CompleteHeadFaceManager = ManagerPrefix + "CompleteHead:Face";

        private const string CompleteArmRightManager = ManagerPrefix + "CompleteArmPair:RightArm";
        private const string CompleteHandRightManager = ManagerPrefix + "CompleteArmPair:RightHand";
        private const string CompleteArmLeftManager = ManagerPrefix + "CompleteArmPair:LeftArm";
        private const string CompleteHandLeftManager = ManagerPrefix + "CompleteArmPair:LeftHand";
        private const string CompleteHandsManager = ManagerPrefix + "CompleteArmPair:Hands";
        private const string CompleteHandsSupport = ManagerPrefix + "CompleteArmPair:HandsSupport";

        private const string FeetManager = ManagerPrefix + "Feet";
        private const string BackManager = ManagerPrefix + "ImplantableBack";
        private const string FaceManager = ManagerPrefix + "ImplantableFace";

        private static readonly string[] HeadInsertionFallback =
        {
            "Back", "Arm", "Leg", "Foot", "Hands", "Feet", "Roots", "Thrown Weapon"
        };

        private static readonly string[] ArmInsertionFallback =
        {
            "Hands", "Feet", "Roots", "Thrown Weapon"
        };

        private static readonly string[] HandsInsertionFallback =
        {
            "Feet", "Roots", "Thrown Weapon"
        };

        private static readonly string[] FeetInsertionFallback =
        {
            "Roots", "Tail", "Thrown Weapon"
        };

        private static readonly string[] BackInsertionFallback =
        {
            "Arm", "Leg", "Foot", "Hands", "Feet", "Roots", "Thrown Weapon"
        };

        private static readonly string[] FaceInsertionFallback =
        {
            "Fungal Outcrop", "Icy Outcrop"
        };

        public static void Reconcile(
            Body body,
            BodyPart root,
            ref int totalAdded,
            ref int totalRemoved,
            ref bool bodyUpdateNeeded)
        {
            if (body == null || root == null || root.Type != "Body")
            {
                return;
            }

            if (QudTweakerOptions.ExtraCompleteHeads <= 0)
            {
                ExtraEquipmentSlotManager.RemoveManagedParts(body, CompleteHeadManager, ref totalRemoved, ref bodyUpdateNeeded);
                ExtraEquipmentSlotManager.RemoveManagedParts(body, CompleteHeadFaceManager, ref totalRemoved, ref bodyUpdateNeeded);
            }
            if (QudTweakerOptions.ExtraCompleteArmPairs <= 0)
            {
                ExtraEquipmentSlotManager.RemoveManagedParts(body, CompleteHandsManager, ref totalRemoved, ref bodyUpdateNeeded);
                ExtraEquipmentSlotManager.RemoveManagedParts(body, CompleteArmRightManager, ref totalRemoved, ref bodyUpdateNeeded);
                ExtraEquipmentSlotManager.RemoveManagedParts(body, CompleteArmLeftManager, ref totalRemoved, ref bodyUpdateNeeded);
                ExtraEquipmentSlotManager.RemoveManagedParts(body, CompleteHandRightManager, ref totalRemoved, ref bodyUpdateNeeded);
                ExtraEquipmentSlotManager.RemoveManagedParts(body, CompleteHandLeftManager, ref totalRemoved, ref bodyUpdateNeeded);
            }
            if (QudTweakerOptions.ExtraFeetPairs <= 0)
            {
                ExtraEquipmentSlotManager.RemoveManagedParts(body, FeetManager, ref totalRemoved, ref bodyUpdateNeeded);
            }
            if (QudTweakerOptions.ExtraImplantableBacks <= 0)
            {
                ExtraEquipmentSlotManager.RemoveManagedParts(body, BackManager, ref totalRemoved, ref bodyUpdateNeeded);
            }
            if (QudTweakerOptions.ExtraImplantableFaces <= 0)
            {
                ExtraEquipmentSlotManager.RemoveManagedParts(body, FaceManager, ref totalRemoved, ref bodyUpdateNeeded);
            }

            // Cleanup above remains available even if another effect has
            // transformed the body root. New cybernetics-compatible parts are
            // still restricted to non-extrinsic Animal anatomy.
            if (!IsImplantable(root, "Body"))
            {
                QudTweakerLog.WarnOnce(
                    "body-expansion-non-animal-root",
                    "Body expansions require one non-extrinsic Animal Body root; no new managed parts were added.");
                return;
            }

            if (QudTweakerOptions.ExtraCompleteHeads > 0)
            {
                try
                {
                    EnsureCompleteHead(body, root, ref totalAdded, ref bodyUpdateNeeded);
                }
                catch (Exception exception)
                {
                    QudTweakerLog.WarnOnce(
                        "body-expansion-head-exception",
                        "The complete extra Head -> Face update stopped safely. Any vanilla parts already attached were retained.",
                        exception);
                }
            }
            if (QudTweakerOptions.ExtraCompleteArmPairs > 0)
            {
                try
                {
                    EnsureCompleteArmPair(body, root, ref totalAdded, ref bodyUpdateNeeded);
                }
                catch (Exception exception)
                {
                    QudTweakerLog.WarnOnce(
                        "body-expansion-arms-exception",
                        "The complete extra Arm pair update stopped safely. Any vanilla parts already attached were retained.",
                        exception);
                }
            }
            if (QudTweakerOptions.ExtraFeetPairs > 0)
            {
                try
                {
                    EnsureFeet(body, root, ref totalAdded, ref bodyUpdateNeeded);
                }
                catch (Exception exception)
                {
                    QudTweakerLog.WarnOnce(
                        "body-expansion-feet-exception",
                        "The extra Feet update stopped safely. Any vanilla part already attached was retained.",
                        exception);
                }
            }
            if (QudTweakerOptions.ExtraImplantableBacks > 0)
            {
                try
                {
                    EnsureBack(body, root, ref totalAdded, ref bodyUpdateNeeded);
                }
                catch (Exception exception)
                {
                    QudTweakerLog.WarnOnce(
                        "body-expansion-back-exception",
                        "The extra implantable Back update stopped safely. Any vanilla part already attached was retained.",
                        exception);
                }
            }
            if (QudTweakerOptions.ExtraImplantableFaces > 0)
            {
                try
                {
                    EnsureFace(body, root, ref totalAdded, ref bodyUpdateNeeded);
                }
                catch (Exception exception)
                {
                    QudTweakerLog.WarnOnce(
                        "body-expansion-face-exception",
                        "The extra implantable Face update stopped safely. Any vanilla part already attached was retained.",
                        exception);
                }
            }
        }

        private static void EnsureCompleteHead(
            Body body,
            BodyPart root,
            ref int totalAdded,
            ref bool bodyUpdateNeeded)
        {
            BodyPart managedHead = FindManaged(body, CompleteHeadManager);
            BodyPart managedFace = FindManaged(body, CompleteHeadFaceManager);
            if (managedHead != null || managedFace != null)
            {
                if (managedHead != null && managedFace == null)
                {
                    BodyPart activeHead = FindActiveManaged(root, CompleteHeadManager);
                    if (IsImplantable(activeHead, "Head")
                        && FindImmediateImplantable(activeHead, "Face") == null)
                    {
                        bodyUpdateNeeded = true;
                        BodyPart repairedFace = activeHead.AddPart(
                            Base: "Face",
                            Laterality: activeHead.Laterality,
                            Manager: CompleteHeadFaceManager,
                            Category: BodyPartCategory.ANIMAL,
                            Extrinsic: false,
                            DoUpdate: false);
                        if (repairedFace != null)
                        {
                            totalAdded++;
                            return;
                        }
                    }
                }
                WarnIfPartial(
                    "body-expansion-partial-head",
                    "complete Head -> Face",
                    managedHead != null && managedFace != null);
                return;
            }

            BodyPart anchorHead = FindImmediateImplantable(root, "Head");
            if (anchorHead == null || FindImmediateImplantable(anchorHead, "Face") == null)
            {
                QudTweakerLog.WarnOnce(
                    "body-expansion-head-no-anchor",
                    "A complete extra Head -> Face requires an active biological Head with a biological Face; this body was left unchanged.");
                return;
            }

            int laterality = ChooseUnusedLaterality(
                root,
                "Head",
                Laterality.LEFT,
                Laterality.RIGHT,
                Laterality.LOWER,
                Laterality.UPPER,
                Laterality.HIND,
                Laterality.FORE,
                Laterality.OUTER,
                Laterality.INNER);

            bodyUpdateNeeded = true;
            BodyPart head = root.AddPartAt(
                Base: "Head",
                Laterality: laterality,
                Manager: CompleteHeadManager,
                Category: BodyPartCategory.ANIMAL,
                Extrinsic: false,
                Dynamic: true,
                InsertAfter: "Head",
                OrInsertBefore: HeadInsertionFallback,
                DoUpdate: false);
            if (head == null)
            {
                return;
            }
            totalAdded++;

            bodyUpdateNeeded = true;
            BodyPart face = head.AddPart(
                Base: "Face",
                Laterality: laterality,
                Manager: CompleteHeadFaceManager,
                Category: BodyPartCategory.ANIMAL,
                Extrinsic: false,
                DoUpdate: false);
            if (face == null)
            {
                QudTweakerLog.WarnOnce(
                    "body-expansion-head-face-add",
                    "The managed extra Head was added, but its Face could not be added. The partial vanilla structure was retained and will not be duplicated.");
                return;
            }
            totalAdded++;
        }

        private static void EnsureCompleteArmPair(
            Body body,
            BodyPart root,
            ref int totalAdded,
            ref bool bodyUpdateNeeded)
        {
            BodyPart rightArm = FindManaged(body, CompleteArmRightManager);
            BodyPart rightHand = FindManaged(body, CompleteHandRightManager);
            BodyPart leftArm = FindManaged(body, CompleteArmLeftManager);
            BodyPart leftHand = FindManaged(body, CompleteHandLeftManager);
            BodyPart hands = FindManaged(body, CompleteHandsManager);
            if (rightArm != null || rightHand != null || leftArm != null || leftHand != null || hands != null)
            {
                // A child nested inside a dismembered Arm is found by
                // FindManaged's recursive dismembered-tree scan, so it is not
                // mistaken for a missing child here. Repair only a genuinely
                // absent Hand beneath its still-active managed Arm.
                if (rightArm != null && leftArm != null && hands != null)
                {
                    if (rightHand == null)
                    {
                        BodyPart activeRightArm = FindActiveManaged(root, CompleteArmRightManager);
                        if (IsImplantable(activeRightArm, "Arm")
                            && FindImmediatePart(activeRightArm, "Hand") == null)
                        {
                            bodyUpdateNeeded = true;
                            rightHand = activeRightArm.AddPart(
                                Base: "Hand",
                                Laterality: activeRightArm.Laterality,
                                SupportsDependent: CompleteHandsSupport,
                                Manager: CompleteHandRightManager,
                                Category: BodyPartCategory.ANIMAL,
                                Extrinsic: false,
                                DoUpdate: false);
                            if (rightHand != null)
                            {
                                totalAdded++;
                            }
                        }
                    }
                    if (leftHand == null)
                    {
                        BodyPart activeLeftArm = FindActiveManaged(root, CompleteArmLeftManager);
                        if (IsImplantable(activeLeftArm, "Arm")
                            && FindImmediatePart(activeLeftArm, "Hand") == null)
                        {
                            bodyUpdateNeeded = true;
                            leftHand = activeLeftArm.AddPart(
                                Base: "Hand",
                                Laterality: activeLeftArm.Laterality,
                                SupportsDependent: CompleteHandsSupport,
                                Manager: CompleteHandLeftManager,
                                Category: BodyPartCategory.ANIMAL,
                                Extrinsic: false,
                                DoUpdate: false);
                            if (leftHand != null)
                            {
                                totalAdded++;
                            }
                        }
                    }
                }

                // The plural Hands node has no parent-child relationship to
                // the Arms. It is safe to restore only when the full managed
                // Arm -> Hand pair is already present.
                if (hands == null
                    && rightArm != null
                    && rightHand != null
                    && leftArm != null
                    && leftHand != null
                    && FindActiveManaged(root, CompleteArmRightManager) != null
                    && FindActiveManaged(root, CompleteHandRightManager) != null
                    && FindActiveManaged(root, CompleteArmLeftManager) != null
                    && FindActiveManaged(root, CompleteHandLeftManager) != null)
                {
                    int handsQualifier = rightArm.Laterality & ~(Laterality.LEFT | Laterality.RIGHT);
                    bodyUpdateNeeded = true;
                    hands = root.AddPartAt(
                        Base: "Hands",
                        Laterality: handsQualifier,
                        DependsOn: CompleteHandsSupport,
                        Manager: CompleteHandsManager,
                        Category: BodyPartCategory.ANIMAL,
                        Extrinsic: false,
                        Dynamic: true,
                        InsertAfter: "Hands",
                        OrInsertBefore: HandsInsertionFallback,
                        DoUpdate: false);
                    if (hands != null)
                    {
                        totalAdded++;
                    }
                }

                if (rightArm != null && rightHand != null && leftArm != null && leftHand != null && hands != null)
                {
                    return;
                }
                WarnIfPartial(
                    "body-expansion-partial-arms",
                    "complete Arm pair -> Hand + Hands",
                    rightArm != null && rightHand != null && leftArm != null && leftHand != null && hands != null);
                return;
            }

            BodyPart anchorRightArm = FindImmediateImplantable(root, "Arm", Laterality.RIGHT);
            BodyPart anchorLeftArm = FindImmediateImplantable(root, "Arm", Laterality.LEFT);
            BodyPart anchorHands = FindImmediateImplantable(root, "Hands");
            if (anchorRightArm == null
                || anchorLeftArm == null
                || anchorHands == null
                || FindImmediatePart(anchorRightArm, "Hand", Laterality.RIGHT) == null
                || FindImmediatePart(anchorLeftArm, "Hand", Laterality.LEFT) == null)
            {
                QudTweakerLog.WarnOnce(
                    "body-expansion-arms-no-anchor",
                    "A complete extra Arm pair requires active left/right Arm -> Hand anchors and a biological Hands slot; this body was left unchanged.");
                return;
            }

            int qualifier = ChooseUnusedArmPairQualifier(root);
            int rightLaterality = qualifier | Laterality.RIGHT;
            int leftLaterality = qualifier | Laterality.LEFT;
            int addedThisCall = 0;

            bodyUpdateNeeded = true;
            BodyPart newRightArm = root.AddPartAt(
                Base: "Arm",
                Laterality: rightLaterality,
                Manager: CompleteArmRightManager,
                Category: BodyPartCategory.ANIMAL,
                Extrinsic: false,
                Dynamic: true,
                InsertAfter: "Arm",
                OrInsertBefore: ArmInsertionFallback,
                DoUpdate: false);
            if (newRightArm == null)
            {
                return;
            }
            totalAdded++;
            addedThisCall++;

            bodyUpdateNeeded = true;
            BodyPart newRightHand = newRightArm.AddPart(
                Base: "Hand",
                Laterality: rightLaterality,
                SupportsDependent: CompleteHandsSupport,
                Manager: CompleteHandRightManager,
                Category: BodyPartCategory.ANIMAL,
                Extrinsic: false,
                DoUpdate: false);
            if (newRightHand != null)
            {
                totalAdded++;
                addedThisCall++;
            }

            bodyUpdateNeeded = true;
            BodyPart newLeftArm = root.AddPartAt(
                InsertAfter: newRightArm,
                Base: "Arm",
                Laterality: leftLaterality,
                Manager: CompleteArmLeftManager,
                Category: BodyPartCategory.ANIMAL,
                Extrinsic: false,
                Dynamic: true,
                DoUpdate: false);
            if (newLeftArm != null)
            {
                totalAdded++;
                addedThisCall++;
                bodyUpdateNeeded = true;
                BodyPart newLeftHand = newLeftArm.AddPart(
                    Base: "Hand",
                    Laterality: leftLaterality,
                    SupportsDependent: CompleteHandsSupport,
                    Manager: CompleteHandLeftManager,
                    Category: BodyPartCategory.ANIMAL,
                    Extrinsic: false,
                    DoUpdate: false);
                if (newLeftHand != null)
                {
                    totalAdded++;
                    addedThisCall++;
                }
            }

            bodyUpdateNeeded = true;
            BodyPart newHands = root.AddPartAt(
                Base: "Hands",
                Laterality: qualifier,
                DependsOn: CompleteHandsSupport,
                Manager: CompleteHandsManager,
                Category: BodyPartCategory.ANIMAL,
                Extrinsic: false,
                Dynamic: true,
                InsertAfter: "Hands",
                OrInsertBefore: HandsInsertionFallback,
                DoUpdate: false);
            if (newHands != null)
            {
                totalAdded++;
                addedThisCall++;
            }

            if (addedThisCall != 5)
            {
                QudTweakerLog.WarnOnce(
                    "body-expansion-arms-add",
                    "The managed extra Arm pair was only partially added. Its vanilla parts were retained and will not be duplicated.");
            }
        }

        private static void EnsureFeet(
            Body body,
            BodyPart root,
            ref int totalAdded,
            ref bool bodyUpdateNeeded)
        {
            if (FindManaged(body, FeetManager) != null)
            {
                return;
            }
            if (FindImmediateImplantable(root, "Feet") == null)
            {
                QudTweakerLog.WarnOnce(
                    "body-expansion-feet-no-anchor",
                    "An extra Feet slot requires an active biological Feet anchor; this body was left unchanged.");
                return;
            }

            int laterality = ChooseUnusedLaterality(
                root,
                "Feet",
                Laterality.HIND,
                Laterality.MID,
                Laterality.FORE,
                Laterality.LOWER,
                Laterality.UPPER,
                Laterality.OUTER,
                Laterality.INNER);
            bodyUpdateNeeded = true;
            BodyPart feet = root.AddPartAt(
                Base: "Feet",
                Laterality: laterality,
                Manager: FeetManager,
                Category: BodyPartCategory.ANIMAL,
                Extrinsic: false,
                Dynamic: true,
                InsertAfter: "Feet",
                OrInsertBefore: FeetInsertionFallback,
                DoUpdate: false);
            if (feet != null)
            {
                totalAdded++;
            }
        }

        private static void EnsureBack(
            Body body,
            BodyPart root,
            ref int totalAdded,
            ref bool bodyUpdateNeeded)
        {
            if (FindManaged(body, BackManager) != null)
            {
                return;
            }
            if (FindImmediateImplantable(root, "Back") == null)
            {
                QudTweakerLog.WarnOnce(
                    "body-expansion-back-no-anchor",
                    "An extra implantable Back requires an active biological Back anchor; this body was left unchanged.");
                return;
            }

            int laterality = ChooseUnusedLaterality(
                root,
                "Back",
                Laterality.LOWER,
                Laterality.UPPER,
                Laterality.HIND,
                Laterality.FORE,
                Laterality.OUTER,
                Laterality.INNER,
                Laterality.LEFT,
                Laterality.RIGHT);
            bodyUpdateNeeded = true;
            BodyPart back = root.AddPartAt(
                Base: "Back",
                Laterality: laterality,
                Manager: BackManager,
                Category: BodyPartCategory.ANIMAL,
                Extrinsic: false,
                Dynamic: true,
                InsertAfter: "Back",
                OrInsertBefore: BackInsertionFallback,
                DoUpdate: false);
            if (back != null)
            {
                totalAdded++;
            }
        }

        private static void EnsureFace(
            Body body,
            BodyPart root,
            ref int totalAdded,
            ref bool bodyUpdateNeeded)
        {
            if (FindManaged(body, FaceManager) != null)
            {
                return;
            }

            BodyPart head = FindPrimaryFaceAnchor(root);
            if (head == null)
            {
                QudTweakerLog.WarnOnce(
                    "body-expansion-face-no-anchor",
                    "An extra implantable Face requires an active biological Head with a biological Face; this body was left unchanged.");
                return;
            }

            int laterality = ChooseUnusedLaterality(
                head,
                "Face",
                Laterality.LOWER,
                Laterality.UPPER,
                Laterality.OUTER,
                Laterality.INNER,
                Laterality.LEFT,
                Laterality.RIGHT,
                Laterality.HIND,
                Laterality.FORE);
            bodyUpdateNeeded = true;
            BodyPart face = head.AddPartAt(
                Base: "Face",
                Laterality: laterality,
                Manager: FaceManager,
                Category: BodyPartCategory.ANIMAL,
                Extrinsic: false,
                Dynamic: true,
                InsertAfter: "Face",
                OrInsertBefore: FaceInsertionFallback,
                DoUpdate: false);
            if (face != null)
            {
                totalAdded++;
            }
        }

        private static BodyPart FindPrimaryFaceAnchor(BodyPart root)
        {
            if (root.Parts == null)
            {
                return null;
            }
            foreach (BodyPart candidate in root.Parts)
            {
                if (!IsImplantable(candidate, "Head"))
                {
                    continue;
                }
                if (FindImmediateImplantable(candidate, "Face") != null)
                {
                    return candidate;
                }
            }
            return null;
        }

        private static BodyPart FindImmediateImplantable(BodyPart parent, string type, int requiredLaterality = Laterality.ANY)
        {
            if (parent == null || parent.Parts == null)
            {
                return null;
            }
            foreach (BodyPart part in parent.Parts)
            {
                if (IsImplantable(part, type)
                    && (requiredLaterality == Laterality.ANY || Laterality.Match(part, requiredLaterality)))
                {
                    return part;
                }
            }
            return null;
        }

        private static BodyPart FindImmediatePart(BodyPart parent, string type, int requiredLaterality = Laterality.ANY)
        {
            if (parent == null || parent.Parts == null)
            {
                return null;
            }
            foreach (BodyPart part in parent.Parts)
            {
                if (part != null
                    && part.Type == type
                    && !part.Extrinsic
                    && part.Category == BodyPartCategory.ANIMAL
                    && (requiredLaterality == Laterality.ANY || Laterality.Match(part, requiredLaterality)))
                {
                    return part;
                }
            }
            return null;
        }

        private static bool IsImplantable(BodyPart part, string type)
        {
            return part != null
                && part.Type == type
                && !part.Extrinsic
                && part.Category == BodyPartCategory.ANIMAL;
        }

        private static BodyPart FindManaged(Body body, string manager)
        {
            BodyPart found = body.GetBody()?.FindByManager(manager);
            if (found != null || body.DismemberedParts == null)
            {
                return found;
            }
            foreach (Body.DismemberedPart dismembered in body.DismemberedParts)
            {
                found = dismembered?.Part?.FindByManager(manager);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static BodyPart FindActiveManaged(BodyPart root, string manager)
        {
            return root?.FindByManager(manager);
        }

        private static int ChooseUnusedArmPairQualifier(BodyPart root)
        {
            int[] candidates =
            {
                Laterality.LOWER,
                Laterality.UPPER,
                Laterality.HIND,
                Laterality.FORE,
                Laterality.OUTER,
                Laterality.INNER
            };
            foreach (int candidate in candidates)
            {
                if (!HasImmediateExactLaterality(root, "Arm", candidate | Laterality.RIGHT)
                    && !HasImmediateExactLaterality(root, "Arm", candidate | Laterality.LEFT)
                    && !HasImmediateExactLaterality(root, "Hands", candidate))
                {
                    return candidate;
                }
            }
            return Laterality.LOWER | Laterality.HIND;
        }

        private static int ChooseUnusedLaterality(BodyPart parent, string type, params int[] candidates)
        {
            foreach (int candidate in candidates)
            {
                if (!HasImmediateExactLaterality(parent, type, candidate))
                {
                    return candidate;
                }
            }
            return Laterality.NONE;
        }

        private static bool HasImmediateExactLaterality(BodyPart parent, string type, int laterality)
        {
            if (parent == null || parent.Parts == null)
            {
                return false;
            }
            foreach (BodyPart part in parent.Parts)
            {
                if (part != null && part.Type == type && part.Laterality == laterality)
                {
                    return true;
                }
            }
            return false;
        }

        private static void WarnIfPartial(string key, string description, bool complete)
        {
            if (!complete)
            {
                QudTweakerLog.WarnOnce(
                    key,
                    "A partial managed " + description + " structure already exists. QudTweaker retained it and did not add a duplicate.");
            }
        }
    }
}
