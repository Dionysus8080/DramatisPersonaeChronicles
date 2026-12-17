// v209: the patcher as a library: run here at build time (Program.cs, Cecil 0.11) and in the game at boot
// (DPBoot, .NET 3.5, Cecil 0.10), so the game's own Assembly-CSharp.dll - MMM's or vanilla - is patched into a copy
// of ours and the original file is never written to.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

public static class PersonaePatcher
{
    public static Action<string> Out = delegate { };
    // 0 = patched, 1 = the input already carries our patch
    public static int Run(string inDll, string helperDll, string outDll, string[] searchDirs)
    {
        // usage: patcher <in Assembly-CSharp.dll> <DramatisPersonae.dll> <out Assembly-CSharp.dll>
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(inDll)));
        resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(helperDll)));
        if (searchDirs != null) foreach (var d in searchDirs) resolver.AddSearchDirectory(d);
        var asm = AssemblyDefinition.ReadAssembly(inDll, new ReaderParameters { AssemblyResolver = resolver, ReadWrite = false, InMemory = true });
        var helperAsm = AssemblyDefinition.ReadAssembly(helperDll, new ReaderParameters { AssemblyResolver = resolver, InMemory = true });
        var mod = asm.MainModule;
        if (mod.Types.Any(t => t.Name == "SnikchPatched" || t.Name == "PersonaePatched")) { Out("already patched"); return 1; }
        var helper = helperAsm.MainModule.Types.First(t => t.Name == "DramatisPersonae");
        MethodReference H(string n) => mod.ImportReference(helper.Methods.First(m => m.Name == n));
        TypeDefinition T(string n) => mod.Types.First(t => t.Name == n);
        MethodDefinition M(TypeDefinition t, string n, int pc) => t.Methods.Single(m => m.Name == n && m.Parameters.Count == pc);

        var actionStatus = T("ActionStatus");
        var unitCtrlrField = actionStatus.Fields.First(f => f.Name == "unitCtrlr");
        var unitController = T("UnitController");
        var missionManager = T("MissionManager");

        // insert instructions before every 'ret'
        void BeforeRets(MethodDefinition m, Func<ILProcessor, Instruction[]> mk)
        {
            var il = m.Body.GetILProcessor();
            m.Body.SimplifyMacros();
            foreach (var ret in m.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret).ToList())
            {
                var ins = mk(il);
                // redirect branches that target this ret to the first injected instruction
                foreach (var i in m.Body.Instructions)
                {
                    if (i.Operand == ret) i.Operand = ins[0];
                    if (i.Operand is Instruction[] arr) for (int k = 0; k < arr.Length; k++) if (arr[k] == ret) arr[k] = ins[0];
                }
                foreach (var h in m.Body.ExceptionHandlers)
                {
                    if (h.TryEnd == ret) h.TryEnd = ins[0];
                    if (h.HandlerEnd == ret) h.HandlerEnd = ins[0];
                }
                foreach (var x in ins) il.InsertBefore(ret, x);
            }
            m.Body.OptimizeMacros();
        }
        void AtStart(MethodDefinition m, Func<ILProcessor, Instruction[]> mk)
        {
            var il = m.Body.GetILProcessor();
            m.Body.SimplifyMacros();
            var first = m.Body.Instructions[0];
            foreach (var x in mk(il)) il.InsertBefore(first, x);
            m.Body.OptimizeMacros();
        }

        // 1. ActionStatus.SetTargets -> FilterTargets(this, this.unitCtrlr)
        BeforeRets(M(actionStatus, "SetTargets", 0), il => new[] {
            il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldfld, unitCtrlrField),
            il.Create(OpCodes.Call, H("FilterTargets")) });
        // 2. ActionStatus.UpdateAvailable -> CheckRequired(this, this.unitCtrlr)
        BeforeRets(M(actionStatus, "UpdateAvailable", 0), il => new[] {
            il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldfld, unitCtrlrField),
            il.Create(OpCodes.Call, H("CheckRequired")) });
        // 3. ActionStatus.Activate start -> OnActivate(this, this.unitCtrlr)
        AtStart(M(actionStatus, "Activate", 0), il => new[] {
            il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldfld, unitCtrlrField),
            il.Create(OpCodes.Call, H("OnActivate")) });
        // 4. UnitController.CanChargeUnit start: if (BlockCharge(this, enemy)) return false;
        AtStart(M(unitController, "CanChargeUnit", 2), il => {
            var cont = unitController.Methods.First(m => m.Name == "CanChargeUnit").Body.Instructions[0];
            return new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("BlockCharge")),
                il.Create(OpCodes.Brfalse, cont), il.Create(OpCodes.Ldc_I4_0), il.Create(OpCodes.Ret) }; });
        // 5. MissionManager.GetAliveEnemies -> FilterEnemies(result, warbandIdx)
        BeforeRets(M(missionManager, "GetAliveEnemies", 1), il => new[] {
            il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("FilterEnemies")) });
        // 6. UnitController.LateUpdate start -> OnLateUpdate(this)
        AtStart(M(unitController, "LateUpdate", 0), il => new[] {
            il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("OnLateUpdate")) });

        // 7. ActionStatus.GetIcon() start: if (HasCustomIcon(this)) return CustomIcon(this);
        AtStart(M(actionStatus, "GetIcon", 0), il => {
            var cont = M(actionStatus, "GetIcon", 0).Body.Instructions[0];
            return new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("HasCustomIcon")), il.Create(OpCodes.Brfalse, cont),
                il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("CustomIcon")), il.Create(OpCodes.Ret) }; });

        // 8. ItemController.SetItem -> OnItemSet(this) (Snikch's blade model)
        BeforeRets(M(T("ItemController"), "SetItem", 3), il => new[] {
            il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("OnItemSet")) });

        // 9. Unit: right after baseAttributesDataMax is loaded -> FixUnitMax(this) (Snikch's own 25 cap)
        {
            var unitT = T("Unit");
            var fld = unitT.Fields.First(f => f.Name == "baseAttributesDataMax");
            int hits = 0;
            foreach (var m in unitT.Methods.Where(m => m.HasBody))
            {
                var st = m.Body.Instructions.Where(i => i.OpCode == OpCodes.Stfld && i.Operand is FieldReference fr && fr.Name == fld.Name).ToList();
                if (st.Count == 0) continue;
                var il = m.Body.GetILProcessor(); m.Body.SimplifyMacros();
                foreach (var x in st) { var c = il.Create(OpCodes.Call, H("FixUnitMax")); il.InsertAfter(x, c); il.InsertAfter(x, il.Create(OpCodes.Ldarg_0)); hits++; }
                m.Body.OptimizeMacros();
                Out("cap hook in Unit." + m.Name);
            }
            if (hits != 1) throw new Exception("expected one baseAttributesDataMax store, found " + hits);
        }


        // 10. zone prefab name: ToLowerString(zoneId) -> ZonePrefab(zoneId) wherever a zone_aoe prefab is loaded (Thanquol's Plague cloud)
        {
            int zh = 0;
            IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts) { foreach (var t in ts) { yield return t; foreach (var n in All(t.NestedTypes)) yield return n; } }
            foreach (var t in All(mod.Types))
                foreach (var m in t.Methods.Where(m => m.HasBody))
                {
                    var ins = m.Body.Instructions;
                    bool seen = false;
                    for (int i = 0; i < ins.Count; i++)
                    {
                        if (ins[i].OpCode == OpCodes.Ldstr && (string)ins[i].Operand == "Assets/prefabs/zone_aoe/") seen = true;
                        if (seen && ins[i].OpCode == OpCodes.Call && ins[i].Operand is MethodReference mr && mr.Name == "ToLowerString"
                            && i > 0 && ins[i - 1].OpCode == OpCodes.Box && ((TypeReference)ins[i - 1].Operand).Name == "ZoneAoeId")
                        { ins[i].Operand = H("ZonePrefab"); zh++; seen = false; Out("zone prefab hook in " + t.Name + "." + m.Name); }
                    }
                }
            if (zh != 2) throw new Exception("expected 2 zone prefab loads, found " + zh);
        }
        // 11. Prometheus.CreateFx start -> FxPre(ref fxName, ref cb) (green-tinted fx)
        {
            var prom = mod.Types.First(t => t.FullName == "Prometheus.Prometheus");
            var cf = prom.Methods.Single(m => m.Name == "CreateFx" && m.Parameters.Count == 2);
            AtStart(cf, il => new[] { il.Create(OpCodes.Ldarga, cf.Parameters[0]), il.Create(OpCodes.Ldarga, cf.Parameters[1]), il.Create(OpCodes.Call, H("FxPre")) });
        }

        // 12. Unit.ApplyTurnStartEnchantments start -> FilthRegen(this) (Thanquol's Bless with Filth regen)
        AtStart(M(T("Unit"), "ApplyTurnStartEnchantments", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("FilthRegen")) });

        // 13. Unit.UpdateAttributes: unitTypeData.MaxOp -> UnitMaxOp(MaxOp, this) (Thanquol's staff +2 OP past the hero cap)
        {
            var ua = M(T("Unit"), "UpdateAttributes", 0);
            var il = ua.Body.GetILProcessor();
            var hits = ua.Body.Instructions.Where(i => (i.OpCode == OpCodes.Callvirt || i.OpCode == OpCodes.Call) && i.Operand is MethodReference mr && mr.Name == "get_MaxOp").ToList();
            if (hits.Count != 1) throw new Exception("expected 1 get_MaxOp in UpdateAttributes, found " + hits.Count);
            var call = il.Create(OpCodes.Call, H("UnitMaxOp"));
            il.InsertAfter(hits[0], call);
            il.InsertAfter(hits[0], il.Create(OpCodes.Ldarg_0));
            Out("max OP hook in Unit.UpdateAttributes");
        }

        // 14. Unit.UpdateEnchantmentsDuration start -> VeilExpiry(this, currentUnit) (Shadow Veil cooldown when the veil runs out)
        {
            var ued = M(T("Unit"), "UpdateEnchantmentsDuration", 2);
            AtStart(ued, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("VeilExpiry")) });
        }
        // 15. UnitMenuController.FinishLoadingBodyParts start -> OnBodyPartsDone(this) (Boneripper's own look)
        AtStart(M(T("UnitMenuController"), "FinishLoadingBodyParts", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("OnBodyPartsDone")) });
        // 16. UnitMenuController.LateUpdate start -> OnMenuLateUpdate(this) (Boneripper's machinery, built once the pose is live)
        AtStart(M(T("UnitMenuController"), "LateUpdate", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("OnMenuLateUpdate")) });

        // 17. Unit.UpdateAttributes: unitTypeData.MaxSp -> UnitMaxSp(MaxSp, this) (Boneripper's collar +1 SP past the cap)
        {
            var ua = M(T("Unit"), "UpdateAttributes", 0);
            var il = ua.Body.GetILProcessor();
            var hits = ua.Body.Instructions.Where(i => (i.OpCode == OpCodes.Callvirt || i.OpCode == OpCodes.Call) && i.Operand is MethodReference mr && mr.Name == "get_MaxSp").ToList();
            if (hits.Count != 1) throw new Exception("expected 1 get_MaxSp in UpdateAttributes, found " + hits.Count);
            il.InsertAfter(hits[0], il.Create(OpCodes.Call, H("UnitMaxSp")));
            il.InsertAfter(hits[0], il.Create(OpCodes.Ldarg_0));
            Out("max SP hook in Unit.UpdateAttributes");
        }
        // 18. UnitController.TriggerEnchantments start -> OnTrigger(this, triggerId) (Boneripper's Pain-Fed Fury)
        AtStart(M(T("UnitController"), "TriggerEnchantments", 3), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("OnTrigger")) });

        // 19. UnitMenuController.OnBodyPartCustomization start -> OnBodyPartsDone(this): customisation changes (preset, colour,
        //     skin, model) reload the body parts through this callback, not FinishLoadingBodyParts
        AtStart(M(T("UnitMenuController"), "OnBodyPartCustomization", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("OnBodyPartsDone")) });

        // v340. UnitController.EventSheathe start: if (CastKeepsStaff(this)) return;   (Thanquol keeps his staff in his paw while casting)
        AtStart(M(unitController, "EventSheathe", 0), il => {
            var es = unitController.Methods.First(m => m.Name == "EventSheathe" && m.Parameters.Count == 0);
            var cont = es.Body.Instructions[0];
            return new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("CastKeepsStaff")),
                il.Create(OpCodes.Brfalse, cont), il.Create(OpCodes.Ret) }; });
        // 20. UnitController.ComputeWound start: if (StabComputeWound(this)) return;   (Shadow Stab: feints, then the assassination)
        AtStart(M(unitController, "ComputeWound", 0), il => {
            var cw = unitController.Methods.First(m => m.Name == "ComputeWound" && m.Parameters.Count == 0);
            var cont = cw.Body.Instructions[0];
            return new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("StabComputeWound")),
                il.Create(OpCodes.Brfalse, cont), il.Create(OpCodes.Ret) }; });
        // 21. UnitMenuController.LaunchAction start -> StabVariation(this)   (right blade, left blade, finisher)
        AtStart(M(T("UnitMenuController"), "LaunchAction", 4), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("StabVariation")) });

        // 22. Item.CanAddRuneMark start: if (!CanRune(this)) return false;   (unique items take no runes)
        {
            var item = T("Item");
            var car = M(item, "CanAddRuneMark", 0);
            AtStart(car, il => { var cont = car.Body.Instructions[0];
                return new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("CanRune")), il.Create(OpCodes.Brtrue, cont), il.Create(OpCodes.Ldc_I4_0), il.Create(OpCodes.Ret) }; });
            // 23. Item.AddRuneMark start: same guard
            var arm = M(item, "AddRuneMark", 3);
            AtStart(arm, il => { var cont = arm.Body.Instructions[0];
                return new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("CanRune")), il.Create(OpCodes.Brtrue, cont), il.Create(OpCodes.Ldc_I4_0), il.Create(OpCodes.Ret) }; });
            // 24. WarbandMenuController.GetAvailableRuneMarks start: unique item -> empty enchant list
            var gar = M(T("WarbandMenuController"), "GetAvailableRuneMarks", 5);
            AtStart(gar, il => { var cont = gar.Body.Instructions[0]; var ret = il.Create(OpCodes.Ret);
                return new[] { il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Ldarg_3), il.Create(OpCodes.Ldarg_S, gar.Parameters[3]), il.Create(OpCodes.Ldarg_S, gar.Parameters[4]),
                    il.Create(OpCodes.Call, H("BlockRunes")), il.Create(OpCodes.Dup), il.Create(OpCodes.Brtrue, ret), il.Create(OpCodes.Pop), il.Create(OpCodes.Br, cont), ret }; });
            Out("rune block hooks");
        }

        // 25. UnitController.InitActionStatus start -> GrantSnikchSkills(this)   (battle only)
        AtStart(M(unitController, "InitActionStatus", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("GrantSnikchSkills")) });
        Out("snikch granted-skills hook");

        // 26. UIInventoryItemDescription.Set end -> ItemDescDone(this, item)   (hide mark block on unique items, measure)
        BeforeRets(M(T("UIInventoryItemDescription"), "Set", 2), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("ItemDescDone")) });
        Out("item desc hook");


        // 31. Unit.IsImpressiveInWarbandManagement start -> if BoneripperOneSlot(this) return false
        //     (v73: in the hideout Boneripper takes one roster slot, as every impressive unit does on the improved roster)
        {
            var g = T("Unit").Properties.First(p => p.Name == "IsImpressiveInWarbandManagement").GetMethod;
            var first = g.Body.Instructions[0];
            AtStart(g, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("BoneripperOneSlot")), il.Create(OpCodes.Brfalse, first),
                il.Create(OpCodes.Ldc_I4_0), il.Create(OpCodes.Ret) });
            Out("boneripper roster hook");
        }

        // 32. Warband.CanPlaceUnitAt start -> if PersonaHenchSlot(unit, toIndex) return true
        //     (v98: Kratch, a hero, may stand in a henchman slot so the whole band takes the field)
        {
            var cp = M(T("Warband"), "CanPlaceUnitAt", 2);
            var first = cp.Body.Instructions[0];
            AtStart(cp, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Call, H("PersonaHenchSlot")), il.Create(OpCodes.Brfalse, first),
                il.Create(OpCodes.Ldc_I4_1), il.Create(OpCodes.Ret) });
            Out("persona henchman-slot hook");
        }

        // 33-36. v99 Dramatis Personae tiers and recruitment
        //   Unit(UnitSave) start -> PersonaSyncSave(us); Unit.AddXp end -> PersonaSyncLive(this);
        //   Unit.GenerateHireUnit end -> PersonaHired(result); Unit.GetHireCost end -> PersonaHireCost(result, this);
        //   WarbandMenuController.GetHireableUnits end -> PersonaFilterHire(result, this)
        {
            var unitT = T("Unit");
            var ctor = unitT.Methods.Single(m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.Name == "UnitSave");
            AtStart(ctor, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaSyncSave")) });
            BeforeRets(M(unitT, "AddXp", 6), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaSyncLive")) });
            BeforeRets(M(unitT, "GenerateHireUnit", 3), il => new[] { il.Create(OpCodes.Call, H("PersonaHired")) });
            BeforeRets(M(unitT, "GetHireCost", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaHireCost")) });
            BeforeRets(M(T("WarbandMenuController"), "GetHireableUnits", 2), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaFilterHire")) });
            BeforeRets(M(T("Mission"), "addUnitTypesToAIWarband", 3), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Call, H("PersonaAIPool")) });
            Out("persona tier + recruitment hooks");
        }

        // 37-40. v101 Personae never die or get injured; their gold items stay theirs
        //   Progressor.CalculateInjuries start -> if PersonaInjuries(unit, endUnit) return true
        //   Unit.AddInjury start -> if PersonaNoInjury(this) return true
        //   EndGameInjuryModule.Setup end -> PersonaInjuryPopup(endUnit)
        //   Chest.GetItems(Unit, UnitSlotId) end -> PersonaFilterChest(result, unit)
        {
            var ci = M(T("Progressor"), "CalculateInjuries", 3);
            // v301: Progressor.CalculateInjuries end -> VetCommit(alive, date, unit, endUnit): warriors who met a Persona
            // (added before the Persona early return below, so that return is left alone, the same in build and boot)
            BeforeRets(ci, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Ldarg_3), il.Create(OpCodes.Call, H("VetCommit")) });
            var f1 = ci.Body.Instructions[0];
            AtStart(ci, il => new[] { il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Ldarg_3), il.Create(OpCodes.Call, H("PersonaInjuries")), il.Create(OpCodes.Brfalse, f1),
                il.Create(OpCodes.Ldc_I4_1), il.Create(OpCodes.Ret) });
            var ai = M(T("Unit"), "AddInjury", 5);
            var f2 = ai.Body.Instructions[0];
            AtStart(ai, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaNoInjury")), il.Create(OpCodes.Brfalse, f2),
                il.Create(OpCodes.Ldc_I4_1), il.Create(OpCodes.Ret) });
            BeforeRets(M(T("EndGameInjuryModule"), "Setup", 1), il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaInjuryPopup")) });
            var gi = T("Chest").Methods.Single(m => m.Name == "GetItems" && m.Parameters.Count == 2 && m.Parameters[0].ParameterType.Name == "Unit");
            BeforeRets(gi, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaFilterChest")) });
            // v218: Progressor.CalculateCostofLosing start -> PersonaCostStart(endUnit); end -> PersonaCostEnd(endUnit)
            var cl = M(T("Progressor"), "CalculateCostofLosing", 1);
            BeforeRets(cl, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaCostEnd")) });
            AtStart(cl, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaCostStart")) });
            // v220: Unit.get_NoLootBag end -> PersonaNoLootBag(result, this)
            BeforeRets(M(T("Unit"), "get_NoLootBag", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaNoLootBag")) });
            Out("persona immortality + item lock hooks");
        }

        // 41. v102 Item.GetIcon start -> s = PersonaItemIcon(this); if (s != null) return s;  (Personae gold item icons)
        {
            var gi = M(T("Item"), "GetIcon", 0);
            var first = gi.Body.Instructions[0];
            AtStart(gi, il => { var pop = il.Create(OpCodes.Pop); return new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaItemIcon")), il.Create(OpCodes.Dup),
                il.Create(OpCodes.Brfalse, pop), il.Create(OpCodes.Ret), pop }; });
            Out("persona item icon hook");
        }

        // 42/43. v108 Gloomsting's ammunition: Progressor.EndGameWarbandProgress end -> KratchAmmoBill(endData, warband);
        //   EndGameXPModule.Set(endUnit, unit) end -> KratchAmmoPopup(unit)
        {
            BeforeRets(M(T("Progressor"), "EndGameWarbandProgress", 2), il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Call, H("KratchAmmoBill")) });
            var xs = T("EndGameXPModule").Methods.Single(m => m.Name == "Set" && m.Parameters.Count == 2);
            BeforeRets(xs, il => new[] { il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Call, H("KratchAmmoPopup")) });
            // v368: the XP slide is skipped for skirmishes and max-rank heroes: any bill not shown yet shows in the camp
            BeforeRets(T("HideoutCamp").Methods.Single(m => m.Name.EndsWith("Enter") && m.Parameters.Count == 1 && m.HasBody), il => new[] { il.Create(OpCodes.Call, H("TreatmentRepair")), il.Create(OpCodes.Call, H("KratchAmmoLeftover")) });   // v390: treatment repair first
            Out("kratch ammo hooks");
        }

        // 27/28. SpellCurse.Enter: start -> SkrolkSpellCurse(this.unitCtrlr); GetRandomRatio call -> PickCurse (Nurgle's miscasts)
        {
            var sc = T("SpellCurse");
            var enter = sc.Methods.Single(m => m.Name == "Enter" && m.Parameters.Count == 1);
            var ucf = sc.Fields.First(f => f.Name == "unitCtrlr");
            int swapped = 0;
            foreach (var ins in enter.Body.Instructions)
                if ((ins.OpCode == OpCodes.Call) && ins.Operand is MethodReference mr && mr.Name == "GetRandomRatio" && mr.DeclaringType.Name == "SpellCurseData")
                { ins.Operand = H("PickCurse"); swapped++; }
            if (swapped != 1) throw new Exception("SpellCurse GetRandomRatio calls: " + swapped);
            AtStart(enter, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldfld, ucf), il.Create(OpCodes.Call, H("SkrolkSpellCurse")) });
            Out("nurgle curse hooks");
        }

        // 45. v123 UnitController.MissionBodyPartsLoaded start: if (PersonaMissionBody(this)) return;  (Personae skip the battle mesh merge and get dressed)
        {
            var mb = T("UnitController").Methods.First(m => m.Name == "MissionBodyPartsLoaded" && m.Parameters.Count == 0);
            AtStart(mb, il => { var cont = mb.Body.Instructions[0];
                return new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaMissionBody")), il.Create(OpCodes.Brfalse, cont), il.Create(OpCodes.Ret) }; });
            Out("persona battle dress hook");
        }
        // 46. v126 UpdateEffects.Enter end -> KratchGloomsight(this.unitCtrlr)  (Kratch's free Perception sweep at turn start)
        {
            var ue = T("UpdateEffects"); var ucf = ue.Fields.First(f => f.Name == "unitCtrlr");
            var en = ue.Methods.First(m => m.Name.EndsWith("Enter") && m.Parameters.Count == 1);
            BeforeRets(en, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldfld, ucf), il.Create(OpCodes.Call, H("KratchGloomsight")) });
            Out("gloomsight hook");
        }
        // 47. v132 LocalizationManager.GetStringById(string[, params]) start: key = LocSwap(key)  (Skrolk's curse is Nurgle's Rot)
        {
            int n = 0;
            foreach (var gm in T("LocalizationManager").Methods.Where(m => m.Name == "GetStringById" && m.Parameters.Count >= 1 && m.Parameters[0].ParameterType.FullName == "System.String").ToList())
            { AtStart(gm, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("LocSwap")), il.Create(OpCodes.Starg_S, gm.Parameters[0]) }); n++; }
            if (n != 2) throw new Exception("GetStringById string overloads: " + n);
            Out("nurgle words hook");
        }
        // 44. v119 Gloomsting's boom: ItemController.Shoot end -> KratchShotBoom(this, shooter)
        {
            { var sm = M(T("ItemController"), "Shoot", 6);   // v136: + targets, noCollisions, parts: the bolt lands where the round does
            BeforeRets(sm, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Ldarg_S, sm.Parameters[3]), il.Create(OpCodes.Ldarg_S, sm.Parameters[4]), il.Create(OpCodes.Call, H("KratchShotBoom")) }); }
            Out("gloomsting boom hook");
        }

        // 45. v140 Unit.RefreshDescription end -> PersonaDescription(this): gold class/type, Dramatis Personae sections
        {
            BeforeRets(M(T("Unit"), "RefreshDescription", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaDescription")) });
            Out("persona description hook");
        }

        // 46. v141 veil sight frees Snikch: UnitController.CheckEngaged start/end -> EngageCheckBegin/End; GetAllEnemies -> FilterEngageEnemies
        {
            var ce = M(unitController, "CheckEngaged", 1);
            AtStart(ce, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("EngageCheckBegin")) });
            BeforeRets(ce, il => new[] { il.Create(OpCodes.Call, H("EngageCheckEnd")) });
            BeforeRets(M(missionManager, "GetAllEnemies", 1), il => new[] { il.Create(OpCodes.Call, H("FilterEngageEnemies")) });
            Out("veil engage hooks");
        }

        // 47. v145 old-world profiles: Unit.GetBaseAttribute(id) return -> PersonaStat(ret, this, id)
        {
            BeforeRets(M(T("Unit"), "GetBaseAttribute", 1), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaStat")) });
            Out("persona profile hook");
        }
        // 48. v145 CloseCombatAttack (and its iterators): Unit.get_DodgeBypass/get_ParryBypass -> DodgeBypassOf/ParryBypassOf(unit)
        {
            int n = 0; var cca = T("CloseCombatAttack");
            foreach (var ty in new[] { cca }.Concat(cca.NestedTypes))
            foreach (var m in ty.Methods.Where(m => m.HasBody))
                foreach (var i in m.Body.Instructions)
                    if ((i.OpCode == OpCodes.Callvirt || i.OpCode == OpCodes.Call) && i.Operand is MethodReference mr && mr.DeclaringType.Name == "Unit"
                        && (mr.Name == "get_DodgeBypass" || mr.Name == "get_ParryBypass"))
                    { i.OpCode = OpCodes.Call; i.Operand = H(mr.Name == "get_DodgeBypass" ? "DodgeBypassOf" : "ParryBypassOf"); n++; }
            Out("bypass guard hooks: " + n);
        }

        // 49. v148 Unit.UpdateAttributes: right after RemoveAppliedEnchantments() -> PersonaGiftAttributes(this)
        {
            var ua = M(T("Unit"), "UpdateAttributes", 0);
            var il = ua.Body.GetILProcessor(); ua.Body.SimplifyMacros();
            var call = ua.Body.Instructions.First(i => (i.OpCode == OpCodes.Call || i.OpCode == OpCodes.Callvirt) && i.Operand is MethodReference mr && mr.Name == "RemoveAppliedEnchantments");
            var c = il.Create(OpCodes.Call, H("PersonaGiftAttributes")); il.InsertAfter(call, c); il.InsertAfter(call, il.Create(OpCodes.Ldarg_0));
            ua.Body.OptimizeMacros();
            Out("persona gift hook");
        }

        // 50. v152 ActionStatus.GetRoll(bool) return -> StabRoll(ret, this, this.unitCtrlr)
        {
            BeforeRets(M(actionStatus, "GetRoll", 1), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldfld, unitCtrlrField), il.Create(OpCodes.Call, H("StabRoll")) });
            Out("stab roll hook");
        }

        // 51. v157 SquadManager.GetSpottedEnemies() return -> FilterSpotted(ret): the veil hides him from the AI's memory too
        {
            BeforeRets(M(T("SquadManager"), "GetSpottedEnemies", 0), il => new[] { il.Create(OpCodes.Call, H("FilterSpotted")) });
            // v219 Out of Sight: MissionManager.CheckFoWVisibility(ctrlr, imprint) end -> OosFoW(ctrlr, imprint);
            //   RefreshFoWTargetMoving(target) end -> OosFoWTarget(target)
            BeforeRets(M(T("MissionManager"), "CheckFoWVisibility", 2), il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Call, H("OosFoW")) });
            BeforeRets(M(T("MissionManager"), "RefreshFoWTargetMoving", 1), il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("OosFoWTarget")) });
            Out("spotted filter hook");
        }

        // 52. v159 LocalizationManager.GetStringById2(string key, params) return -> LocFill(ret, key): Persona texts quote live numbers
        {
            var g2 = T("LocalizationManager").Methods.Single(m => m.Name == "GetStringById2" && m.Parameters.Count == 2 && m.Parameters[0].ParameterType.FullName == "System.String");
            BeforeRets(g2, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("LocFill")) });
            Out("text numbers hook");
        }

        // 53. v164 SkillsWheelModule.ShowSkills/ShowSpells: start -> PersonaWheelPrep(this, spells), end -> PersonaWheelTidy(this, spells)
        {
            var swm = T("SkillsWheelModule");
            foreach (var row in new[] { new object[] { "ShowSkills", 4, 0 }, new object[] { "ShowSpells", 3, 1 } })
            {
                string name = (string)row[0]; int argc = (int)row[1], sp = (int)row[2];
                AtStart(M(swm, name, argc), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(sp == 1 ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0), il.Create(OpCodes.Call, H("PersonaWheelPrep")) });
                BeforeRets(M(swm, name, argc), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(sp == 1 ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0), il.Create(OpCodes.Call, H("PersonaWheelTidy")) });
            }
            Out("persona skill wheel hook");
        }

        // 54. v169 Unit.CalculateProgressionPoints end -> PersonaBakedPoints(this): skills baked into a Persona's own stay paid
        {
            BeforeRets(M(T("Unit"), "CalculateProgressionPoints", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaBakedPoints")) });
            Out("baked skill points hook");
        }

        // 55. v169 Unit.AddEnchantment start -> PersonaEnchantLog(this, id, provider): combat log for baked-in Persona effects
        {
            AtStart(M(T("Unit"), "AddEnchantment", 5), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Call, H("PersonaEnchantLog")) });
            Out("baked effect log hook");
        }

        // 56. v172 SkillsShop.UnitHasSkillLine end -> ItemSpellLine(ret, unit, line): the Spells tab opens for item-granted spells
        {
            BeforeRets(M(T("SkillsShop"), "UnitHasSkillLine", 2), il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Call, H("ItemSpellLine")) });
            Out("item spell line hook");
        }

        // 57. v173 Item.GetRuneIcon end -> PersonaRuneIcon(ret, this): no empty Mark socket on gold Persona items
        {
            BeforeRets(M(T("Item"), "GetRuneIcon", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaRuneIcon")) });
            Out("persona rune icon hook");
        }

        // 58. v177 WarbandMenuController(WarbandSave) start -> PersonaAIMirror(save): enemy Personae wear their own look
        {
            var wmc = T("WarbandMenuController").Methods.Single(m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 1 && m.Parameters[0].ParameterType.Name == "WarbandSave");
            AtStart(wmc, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaAIMirror")) });
            Out("persona AI mirror hook");
        }
        // 58c. v224 Unit.Roll(Tyche, int, AttributeId, bool, bool, int) start -> target = PersonaPoisonTarget(this, target, attr)
        {
            var roll = T("Unit").Methods.Single(m => m.Name == "Roll" && m.Parameters.Count == 6);
            AtStart(roll, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Ldarg_3), il.Create(OpCodes.Call, H("PersonaPoisonTarget")), il.Create(OpCodes.Starg, roll.Parameters[1]) });
            Out("venom knows venom hook");
        }
        // 58d. v237 WarbandSlotPlacementModule.Set(warband, positions, ratingMin, ratingMax) start -> ratingMax = PersonaRatingCap(ratingMax)
        {
            var set = T("WarbandSlotPlacementModule").Methods.Single(m => m.Name == "Set" && m.Parameters.Count == 4);
            AtStart(set, il => new[] { il.Create(OpCodes.Ldarg, set.Parameters[3]), il.Create(OpCodes.Call, H("PersonaRatingCap")), il.Create(OpCodes.Starg, set.Parameters[3]) });
            Out("no rating ceiling outside lobbies hook");
        }
        // 58e. v238 MissionLoader.DeployInZone(warCtrlr, zone, int nodeTypes, units, idx): once auto-deploy is decided, before any
        // unit is placed -> PersonaSpawnRoom(nodes, impressiveNodes, units, idx), so a crowded zone never runs out of points
        {
            var dz = T("MissionLoader").Methods.Single(m => m.Name == "DeployInZone" && m.Parameters.Count == 5 && m.Parameters[2].ParameterType.FullName == "System.Int32");
            dz.Body.SimplifyMacros();
            var ins = dz.Body.Instructions;
            int at = -1;
            for (int i = 0; i < ins.Count - 1; i++)
                if (ins[i].OpCode == OpCodes.Ldfld && ins[i].Operand is FieldReference fr && fr.Name == "autoDeploy" && ins[i + 1].OpCode.FlowControl == FlowControl.Cond_Branch) { at = i + 2; break; }
            if (at < 0) throw new Exception("DeployInZone: auto-deploy test not found");
            // the three List<SpawnNode> locals, in the order made: wagon points, points, impressive points
            var lists = new List<VariableDefinition>();
            for (int i = 0; i < ins.Count - 1 && lists.Count < 3; i++)
                if (ins[i].OpCode == OpCodes.Newobj && ins[i].Operand is MethodReference ctor && ctor.DeclaringType.FullName == "System.Collections.Generic.List`1<SpawnNode>" && ins[i + 1].Operand is VariableDefinition vd)
                    lists.Add(vd);
            if (lists.Count != 3) throw new Exception("DeployInZone: spawn point lists not found (" + lists.Count + ")");
            var il = dz.Body.GetILProcessor();
            var target = ins[at];
            var add = new[] { il.Create(OpCodes.Ldloc, lists[1]), il.Create(OpCodes.Ldloc, lists[2]), il.Create(OpCodes.Ldarg, dz.Parameters[3]), il.Create(OpCodes.Ldarg, dz.Parameters[4]), il.Create(OpCodes.Call, H("PersonaSpawnRoom")) };
            foreach (var x in add) il.InsertBefore(target, x);
            foreach (var x in ins) if (x.Operand == target && x != add[0]) x.Operand = add[0];   // a jump to that point runs the check too
            dz.Body.OptimizeMacros();
            Out("spawn room hook");
        }
        // 58b. v223 HideoutCustomization: a Persona's preset list starts with "his own look" (skin, parts, colours)
        {
            var hc = T("HideoutCustomization");
            BeforeRets(M(hc, "SelectUnit", 1), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaLookPresets")) });
            AtStart(M(hc, "OnPresetChanged", 1), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaLookPick")) });
            Out("persona own-look preset hooks");
        }

        // 59b. v242 Unit.CanLearnSkill(SkillData, out string) end -> PersonaCanLearn(ret, this, skill, ref reason): skills a Persona may not learn
        {
            BeforeRets(M(T("Unit"), "CanLearnSkill", 2), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Call, H("PersonaCanLearn")) });
            Out("persona skill ban hook");
        }

        // 59c. v243 Unit.EndLearnSkill(bool) end -> PersonaLearned(this): a learned vanilla spell takes the Persona's own form
        {
            BeforeRets(M(T("Unit"), "EndLearnSkill", 1), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaLearned")) });
            Out("persona own-spin learn hook");
        }

        // 59. v177 UnitController.GetMeleeHitRoll(bool) end -> DuelRoll(ret, this, updateModifiers): Blade Knows Blade
        {
            BeforeRets(M(unitController, "GetMeleeHitRoll", 1), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("DuelRoll")) });
            Out("duel roll hook");
        }

        // 60. v177 AIController.CheckFilters(ActionStatus) end -> PersonaAIFilter(ret, this, action): AI Personae use their skills wisely
        {
            BeforeRets(M(T("AIController"), "CheckFilters", 1), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaAIFilter")) });
            Out("persona AI filter hook");
        }

        // 61. v181 UnitController.UpdateTargetData(raySrc, maxSqrDist, targetData) start -> raySrc = KratchMuzzleSrc(this, raySrc, targetData): Long Barrel
        {
            AtStart(M(unitController, "UpdateTargetData", 3), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg_3), il.Create(OpCodes.Call, H("KratchMuzzleSrc")), il.Create(OpCodes.Starg_S, M(unitController, "UpdateTargetData", 3).Parameters[0]) });
            Out("long barrel hook");
        }


        // 62. v198 the Personae's chronicle
        //   UnitController.CheckOutOfAction(damageDealer) start -> ChronDamage(this, damageDealer)
        //   Unit.Roll(tyche, target, attr, reverse, apply, mod) return -> ChronRoll(ret, this, target, attr, reverse, mod)
        //   UnitDescriptionModule.SetTab(tab) end -> ChronTab(this, tab)
        {
            AtStart(M(unitController, "CheckOutOfAction", 1), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("ChronDamage")) });
            var roll = M(T("Unit"), "Roll", 6);
            BeforeRets(roll, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Ldarg_3), il.Create(OpCodes.Ldarg, roll.Parameters[3]), il.Create(OpCodes.Ldarg, roll.Parameters[5]), il.Create(OpCodes.Call, H("ChronRoll")) });
            BeforeRets(M(T("UnitDescriptionModule"), "SetTab", 1), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("ChronTab")) });
            Out("chronicle hooks");
        }


        // 64. v200 Unit.GetRating return -> PersonaRating(ret, this)
        {
            BeforeRets(M(T("Unit"), "GetRating", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaRating")) });
            Out("persona rating hook");
        }

        // 63. v199 install modes and the main menu badge
        //   UnitController.FirstSyncInit(save, guid, warbandIdx, playerIdx, playerTypeId, ...) start -> PersonaSideNote(save, playerTypeId)
        //   MainMenuStartView.StateEnter end -> PersonaMenuBadge(this)
        //   Chest.AddItem(ItemId, ...) start -> if (PersonaChestRefuse(itemId)) return false;
        {
            var fsi = M(unitController, "FirstSyncInit", 8);
            AtStart(fsi, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Ldarg, fsi.Parameters[4]), il.Create(OpCodes.Call, H("PersonaSideNote")) });
            BeforeRets(M(T("MainMenuStartView"), "StateEnter", 0), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("PersonaMenuBadge")) });
            var add = M(T("Chest"), "AddItem", 7);
            AtStart(add, il => { var cont = add.Body.Instructions[0];
                return new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("PersonaChestRefuse")), il.Create(OpCodes.Brfalse, cont), il.Create(OpCodes.Ldc_I4_0), il.Create(OpCodes.Ret) }; });
            Out("mode hooks");
        }

        // 65. v203 UnitController.SendAskInterruption(actionId, senderUID, pos, rot) start -> if (VeilInterrupt(this, senderUID)) return;
        //   Overwatch and Ambush stances fire on whoever moves in sight without asking the targeting rules: the veil hides him there too
        {
            var sai = M(unitController, "SendAskInterruption", 4);
            AtStart(sai, il => { var cont = sai.Body.Instructions[0];
                return new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_2), il.Create(OpCodes.Call, H("VeilInterrupt")), il.Create(OpCodes.Brfalse, cont), il.Create(OpCodes.Ret) }; });
            Out("veil interrupt hook");
        }

        // 66. v205 ActionStatus.UpdateAvailable start -> InterruptGuard(): an Overwatch/Ambush interrupter taken out of action
        //   before his own turn flow resumes leaves MissionManager.interruptingUnit set, and every action of the unit he
        //   interrupted stays greyed out forever (the soft-lock in the user's v204 test)
        AtStart(M(actionStatus, "UpdateAvailable", 0), il => new[] { il.Create(OpCodes.Call, H("InterruptGuard")) });
        Out("interrupt guard hook");

        // 67-70. v209: the mod beside MMM, never inside it (helper/Standalone.cs)
        {
            // 67. DBConnector.Connect(path) start: path = DbRedirect(path)
            var con = M(T("DBConnector"), "Connect", 1);
            AtStart(con, il => new[] { il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("DbRedirect")), il.Create(OpCodes.Starg, con.Parameters[0]) });
            // 68. end of LocalizationManager.ParseFile: this.ParseDirectory(LocDir())
            var lm = T("LocalizationManager");
            var pd = M(lm, "ParseDirectory", 1);
            BeforeRets(M(lm, "ParseFile", 1), il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("LocDir")), il.Create(OpCodes.Call, pd) });
            // 69. AssetBundleLoader: every AssetBundle.LoadFromFile*/CreateFromFile*(path) -> (BundlePath(path))
            int bh = 0;
            foreach (var m in T("AssetBundleLoader").Methods.Where(x => x.HasBody))
            {
                var il = m.Body.GetILProcessor();
                foreach (var ins in m.Body.Instructions.ToList())
                {
                    var mr = ins.Operand as MethodReference;
                    if ((ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt) && mr != null && mr.DeclaringType.Name == "AssetBundle"
                        && (mr.Name.StartsWith("LoadFromFile") || mr.Name.StartsWith("CreateFromFile")) && mr.Parameters.Count == 1)
                    { il.InsertBefore(ins, il.Create(OpCodes.Call, H("BundlePath"))); bh++; }
                }
            }
            if (bh == 0) throw new Exception("no asset bundle load found in AssetBundleLoader");
            // 70. SkillHelper.GetIcon(SkillData) start: var s = OwnSkillIcon(skillData); if (s != null) return s;
            var gi = T("SkillHelper").Methods.Single(x => x.Name == "GetIcon" && x.Parameters.Count == 1 && x.Parameters[0].ParameterType.Name == "SkillData");
            AtStart(gi, il => { var cont = gi.Body.Instructions[0]; var pop = il.Create(OpCodes.Pop);
                return new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Call, H("OwnSkillIcon")), il.Create(OpCodes.Dup), il.Create(OpCodes.Brfalse, pop),
                    il.Create(OpCodes.Ret), pop }; });
            Out("standalone hooks: database, texts, " + bh + " bundle load(s), skill icons");
        }

        // 71. v253 SpellCasting.Enter: spellSuccess = TestSpellRoll(roll, unitCtrlr) (developer test battle: spells land, or slip on demand)
        {
            var sc = T("SpellCasting");
            var en = sc.Methods.Single(m => m.Name.EndsWith("Enter") && m.Parameters.Count == 1 && m.HasBody);
            var uf = sc.Fields.Single(f => f.Name == "unitCtrlr");
            var il = en.Body.GetILProcessor();
            var hits = en.Body.Instructions.Where(i => i.OpCode == OpCodes.Stfld && i.Operand is FieldReference f && f.Name == "spellSuccess"
                && i.Previous != null && (i.Previous.OpCode == OpCodes.Callvirt || i.Previous.OpCode == OpCodes.Call) && i.Previous.Operand is MethodReference mr && mr.Name == "Roll").ToList();
            if (hits.Count != 1) throw new Exception("expected 1 rolled spellSuccess in SpellCasting.Enter, found " + hits.Count);
            il.InsertBefore(hits[0], il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(hits[0], il.Create(OpCodes.Ldfld, uf));
            il.InsertBefore(hits[0], il.Create(OpCodes.Call, H("TestSpellRoll")));
            // v361: SpellCasting.Enter start -> CastPoseGo(unitCtrlr): our casting pose takes him before the game's cast clip gets a frame
            AtStart(en, x => new[] { x.Create(OpCodes.Ldarg_0), x.Create(OpCodes.Ldfld, uf), x.Create(OpCodes.Call, H("CastPoseGo")) });
            // v363: UnitController.EventSpellShoot start -> CastPoseShoot(this): the release, Thanquol's slam lands on it
            AtStart(T("UnitController").Methods.Single(m => m.Name == "EventSpellShoot" && m.Parameters.Count == 0), x => new[] { x.Create(OpCodes.Ldarg_0), x.Create(OpCodes.Call, H("CastPoseShoot")) });
            Out("test spell roll hook");
        }

        // 72. v258 SpellDescModule.Set(SkillData,string) end: SpellCurseTitle(this, skillData) (a caster's own name for the curse line)
        {
            var sd = T("SpellDescModule");
            var set = sd.Methods.Single(m => m.Name == "Set" && m.Parameters.Count == 2 && m.Parameters[0].ParameterType.Name == "SkillData");
            BeforeRets(set, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("SpellCurseTitle")) });
            Out("spell curse title hook");
        }

        // 73. v260 SkillDescModule.Set(SkillData,string) end: SkillCardTidy(this, skillData) (no mastery block that only repeats the card)
        {
            var kd = T("SkillDescModule");
            var set = kd.Methods.Single(m => m.Name == "Set" && m.Parameters.Count == 2 && m.Parameters[0].ParameterType.Name == "SkillData");
            BeforeRets(set, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldarg_1), il.Create(OpCodes.Call, H("SkillCardTidy")) });
            Out("skill card tidy hook");
        }

        // 74. v294 Mission.GetProcWarband(rating, warRank, warUnitsCount, ...) start (the iterator's stub):
        // e = OppProcWarband(all 10 args); if (e != null) return e;  -> matched opposition (helper/Opposition.cs)
        {
            var gp = T("Mission").Methods.Single(m => m.Name == "GetProcWarband" && m.Parameters.Count == 10);
            var il = gp.Body.GetILProcessor();
            gp.Body.SimplifyMacros();
            var first = gp.Body.Instructions[0];
            var ins = new List<Instruction>();
            for (int a = 0; a < 10; a++) ins.Add(il.Create(OpCodes.Ldarg, gp.Parameters[a]));
            ins.Add(il.Create(OpCodes.Call, H("OppProcWarband")));
            ins.Add(il.Create(OpCodes.Dup));
            var pop = il.Create(OpCodes.Pop);
            ins.Add(il.Create(OpCodes.Brfalse, pop));
            ins.Add(il.Create(OpCodes.Ret));
            ins.Add(pop);
            foreach (var x in ins) il.InsertBefore(first, x);
            gp.Body.OptimizeMacros();
            Out("matched opposition hook");
        }

        // 76. v397 AIMoveOnPathRange.Execute start -> KratchAiStep(this.unitCtrlr): an AI Kratch walking to shoot is marked
        //     for this frame, so the shot only opens where his slave has room to plant the pavise
        {
            var mr = M(T("AIMoveOnPathRange"), "Execute", 1);
            var fUc = mod.ImportReference(T("AIBase").Fields.First(f => f.Name == "unitCtrlr"));
            AtStart(mr, il => new[] { il.Create(OpCodes.Ldarg_0), il.Create(OpCodes.Ldfld, fUc), il.Create(OpCodes.Call, H("KratchAiStep")) });
            Out("kratch AI footing hook");
        }

        // 75. v310 Stupidity.Enter: unit.HasEnchantment(MENTAL_CONDITION_STUPIDITY) -> StupidityOf(unit, id)
        //     (Boneripper is driven by Thanquol's will: no Dim as the Vats test; helper/StatProfile.cs)
        {
            var st = T("Stupidity");
            var en = st.Methods.Single(m => m.Name.EndsWith("Enter") && m.Parameters.Count == 1 && m.HasBody);
            int n = 0;
            foreach (var ins in en.Body.Instructions)
                if ((ins.OpCode == OpCodes.Call || ins.OpCode == OpCodes.Callvirt) && ins.Operand is MethodReference mr && mr.Name == "HasEnchantment" && mr.Parameters.Count == 1)
                { ins.OpCode = OpCodes.Call; ins.Operand = H("StupidityOf"); n++; }
            if (n < 1) throw new Exception("Stupidity HasEnchantment calls: " + n);
            Out("no stupidity for Boneripper hook: " + n);
        }

        mod.Types.Add(new TypeDefinition("", "PersonaePatched", TypeAttributes.NotPublic | TypeAttributes.Sealed | TypeAttributes.Abstract, mod.TypeSystem.Object));
        asm.Write(outDll);
        Out("patched OK");
        return 0;
    }
}
