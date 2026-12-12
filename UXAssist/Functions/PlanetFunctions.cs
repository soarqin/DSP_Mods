using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace UXAssist.Functions;

public static class PlanetFunctions
{
    public static ConfigEntry<int> OrbitalCollectorMaxBuildCount;
    public static ConfigEntry<bool> ReturnBuildingsOnInitializeEnabled;
    public static ConfigEntry<bool> ReturnLogisticStorageItemsOnInitializeEnabled;
    public static ConfigEntry<bool> ReturnBeltAFactoryItemsOnInitializeEnabled;

    private const int OrbitalCollectorItemId = 2105;

    public static void DismantleAll(bool toBag)
    {
        var player = GameMain.mainPlayer;
        if (player == null) return;
        var planet = GameMain.localPlanet;
        var factory = planet?.factory;
        if (factory == null) return;
        foreach (var etd in factory.entityPool)
        {
            if (etd.id == 0) continue;
            var stationId = etd.stationId;
            if (stationId > 0)
            {
                var sc = GameMain.localPlanet.factory.transport.stationPool[stationId];
                if (sc is null || sc.id != stationId) continue;
                if (toBag)
                {
                    for (var i = sc.storage.Length - 1; i >= 0; i--)
                    {
                        var added = player.TryAddItemToPackage(sc.storage[i].itemId, sc.storage[i].count, sc.storage[i].inc, true, etd.id);
                        if (added > 0) UIItemup.Up(sc.storage[i].itemId, added);
                        sc.storage[i].count = 0;
                    }
                }
                else
                {
                    for (var i = sc.storage.Length - 1; i >= 0; i--)
                    {
                        sc.storage[i].count = 0;
                    }
                }
            }
            if (toBag)
            {
                int protoId = 0;
                factory.DismantleFinally(player, etd.id, ref protoId);
            }
            else
            {
                var objId = etd.id;
                factory.BeforeDismantleObject(objId);
                factory.RemoveEntityWithComponents(objId, false);
                factory.OnDismantleObject(objId);
            }
        }
    }

    public static void RecreatePlanet(bool revertReform)
    {
        var gameData = GameMain.data;
        var player = gameData?.mainPlayer;
        var factory = gameData?.localLoadedPlanetFactory;
        if (player == null || factory == null || player.factory != factory || !factory.planet.factoryModel) return;
        var planet = factory.planet;
        var uiGame = UIRoot.instance.uiGame;
        if (uiGame)
        {
            uiGame.ShutAllFunctionWindow();
            uiGame.ShutAllFullScreens();
        }
        player.controller.actionBuild.Close();
        player.controller.actionInspect.InspectNothing();

        var returnedItems = CollectReturnedItems(factory, ReturnBuildingsOnInitializeEnabled.Value,
            ReturnLogisticStorageItemsOnInitializeEnabled.Value, ReturnBeltAFactoryItemsOnInitializeEnabled.Value);
        ResetPlayerTargets(player, factory, revertReform);
        DisconnectTransport(factory.transport);
        DetachRelays(planet);

        // UnloadFactory releases local models, physics and audio in bulk. Notify their external owners first.
        for (var id = factory.entityCursor - 1; id > 0; id--)
        {
            ref var ed = ref factory.entityPool[id];
            if (ed.id != id) continue;

            factory.BeforeDismantleObject(id);
            player.controller.actionBuild.NotifyDismantled(id);
            factory.skillSystem.OnRemovingSkillTarget(id, planet.astroId, ETargetType.Entity);

            if (ed.markerId != 0)
            {
                factory.digitalSystem.RemoveMarkerComponent(ed.markerId);
                ed.markerId = 0;
            }

            factory.OnDismantleObject(id);
        }

        for (var id = factory.prebuildCursor - 1; id > 0; id--)
        {
            ref var pb = ref factory.prebuildPool[id];
            if (pb.id != id) continue;
            // Statistics plans track prebuilds by negative object IDs.
            factory.BeforeDismantleObject(-id);
            player.controller.actionBuild.NotifyDismantled(-id);
            factory.NotifyPrebuildChange(id, -1);
            factory.skillSystem.OnRemovingSkillTarget(id, planet.astroId, ETargetType.Prebuild);
            factory.OnDismantleObject(-id);
        }

        for (var i = factory.craftCursor - 1; i > 0; i--)
        {
            if (factory.craftPool[i].id == i)
                factory.skillSystem.OnRemovingSkillTarget(i, planet.astroId, ETargetType.Craft);
        }

        for (var i = factory.enemyCursor - 1; i > 0; i--)
        {
            if (factory.enemyPool[i].id != i) continue;
            // Native removal owns combat stats for non-base enemies.
            factory.KillEnemyFinally(i, ref CombatStat.empty);
        }
        if (uiGame && uiGame.dfAssaultTip) uiGame.dfAssaultTip.ClearAllSpots();

        for (var i = factory.ruinCursor - 1; i > 0; i--)
        {
            if (factory.ruinPool[i].id == i)
                factory.skillSystem.OnRemovingSkillTarget(i, planet.astroId, ETargetType.Ruin);
        }
        RemovePlanetCombatStats(factory);

        var planetId = planet.id;
        var gameScenario = GameMain.gameScenario;
        if (gameScenario != null)
        {
            var genPool = factory.powerSystem?.genPool;
            if (genPool != null)
            {
                foreach (var pgc in genPool)
                {
                    if (pgc.id <= 0) continue;
                    int protoId = factory.entityPool[pgc.entityId].protoId;
                    gameScenario.achievementLogic.NotifyBeforeDismantleEntity(planetId, protoId, pgc.entityId);
                    gameScenario.NotifyOnDismantleEntity(planetId, protoId, pgc.entityId);
                }
            }
        }

        if (revertReform)
        {
            factory.PlanetReformRevert();
        }

        var warningSystem = gameData.warningSystem;
        for (var i = warningSystem.warningCursor - 1; i > 0; i--)
        {
            ref var warning = ref warningSystem.warningPool[i];
            if (warning.id != i) continue;
            if (warning.factoryId == factory.index || (warning.factoryId == -4 && warning.astroId == planetId))
                warningSystem.RemoveWarningData(i);
        }

        // Reset clears renderer instances but not the deferred removal queues. Drain those
        // before the new factory reuses model IDs, including those of regenerated vegetation.
        var model = planet.factoryModel;
        model.gpuiManager.LateUpdate();
        model.bpgpuiManager.LateUpdate();
        model.enabled = false;
        planet.UnloadFactory();

        // Release native buffers and unsubscribe the old transport before installing replacements.
        factory.transport.Free();
        factory.cargoContainer.Free();
        factory.blockContainer.Free();
        factory.enemySystem.Free();
        ClearObjectPools(factory);
        factory.cargoContainer = new CargoContainer();
        factory.cargoTraffic = new CargoTraffic(planet);
        factory.blockContainer = new MiniBlockContainer();
        factory.factoryStorage = new FactoryStorage(planet);
        factory.powerSystem = new PowerSystem(planet);
        factory.constructionSystem = new ConstructionSystem(planet);
        if (factory.veinPool != null)
        {
            for (var i = factory.veinPool.Length - 1; i >= 0; i--)
            {
                ref var vein = ref factory.veinPool[i];
                if (vein.id != i) continue;
                vein.minerCount = 0;
                vein.minerId0 = 0;
                vein.minerId1 = 0;
                vein.minerId2 = 0;
                vein.minerId3 = 0;
            }
        }
        factory.factorySystem = new FactorySystem(planet);
        factory.enemySystem = new EnemyDFGroundSystem(planet);
        factory.combatGroundSystem = new CombatGroundSystem(planet);
        factory.defenseSystem = new DefenseSystem(planet);
        // Dashboard plans cache the shield itself, even after all generators have been removed.
        var oldField = factory.planetATField;
        factory.planetATField = new PlanetATField(planet);
        var plans = gameData.statistics.charts.statPlans;
        for (var i = 1; i < plans.cursor; i++)
        {
            if (plans.buffer[i] is PlanetATFieldStatPlan plan && plan._field == oldField)
                plan.field = null;
        }
        oldField.Free();

        factory.transport = new PlanetTransport(gameData, planet);
        factory.transport.Init();
        factory.RefreshHashSystems();
        // Preserve terrain colors and GPU buffers, but discard the old base and ruin exclusion zones.
        factory.platformSystem.ResetStateArea();
        var reformState = factory.platformSystem.reformState;
        if (reformState != null) Array.Clear(reformState, 0, reformState.Length);
        factory.digitalSystem = new DigitalSystem(planet) { planetTodo = factory.digitalSystem.planetTodo };
        factory.RecalculateAllVeinGroups();

        ReloadFactory(planet);

        foreach (var kvp in returnedItems)
        {
            var added = player.TryAddItemToPackage(kvp.Key, (int)kvp.Value.count, kvp.Value.inc, true);
            if (added > 0) UIItemup.Up(kvp.Key, added);
        }
    }

    private static Dictionary<int, (long count, int inc)> CollectReturnedItems(PlanetFactory factory,
        bool returnBuildings, bool returnLogisticStorageItems, bool returnBeltAFactoryItems)
    {
        var returnedItems = new Dictionary<int, (long count, int inc)>();

        static void AddReturnedItem(int itemId, int count, int inc, Dictionary<int, (long count, int inc)> returnedItems)
        {
            if (returnedItems.TryGetValue(itemId, out var value))
            {
                returnedItems[itemId] = (value.count + count, value.inc + inc);
            }
            else
            {
                returnedItems[itemId] = (count, inc);
            }
        }

        if (returnBuildings || returnBeltAFactoryItems)
        {
            var factoryStorage = factory.factoryStorage;
            var factorySystem = factory.factorySystem;
            var planetTransport = factory.transport;
            var defenseSystem = factory.defenseSystem;
            var powerSystem = factory.powerSystem;
            var cargoTraffic = factory.cargoTraffic;
            for (var i = factory.entityCursor - 1; i > 0; i--)
            {
                ref var ed = ref factory.entityPool[i];
                if (ed.id != i) continue;
                if (ed.protoId <= 0) continue;
                if (returnBuildings) AddReturnedItem(ed.protoId, 1, 0, returnedItems);
                if (!returnBeltAFactoryItems) continue;
                #region Storage Items
                var storageId = ed.storageId;
                if (storageId > 0)
                {
                    var storage = factoryStorage.storagePool[storageId];
                    if (storage != null)
                    {
                        for (var j = storage.size - 1; j >= 0; j--)
                        {
                            var count = storage.grids[j].count;
                            if (count <= 0) continue;
                            AddReturnedItem(storage.grids[j].itemId, count, storage.grids[j].inc, returnedItems);
                        }
                    }
                }
                #endregion
                #region Tank Items
                var tankId = ed.tankId;
                if (tankId > 0)
                {
                    ref var tank = ref factoryStorage.tankPool[tankId];
                    var fluidId = tank.fluidId;
                    var fluidCount = tank.fluidCount;
                    if (fluidId > 0 && fluidCount > 0) AddReturnedItem(fluidId, fluidCount, tank.fluidInc, returnedItems);
                }
                #endregion
                #region Miner Items
                var minerId = ed.minerId;
                if (minerId > 0)
                {
                    ref var miner = ref factorySystem.minerPool[minerId];
                    var productId = miner.productId;
                    var productCount = miner.productCount;
                    if (productId > 0 && productCount > 0) AddReturnedItem(productId, productCount, 0, returnedItems);
                }
                #endregion
                #region Inserter Items
                var inserterId = ed.inserterId;
                if (inserterId > 0)
                {
                    ref var inserter = ref factorySystem.inserterPool[inserterId];
                    var itemId = inserter.itemId;
                    var itemCount = inserter.itemCount;
                    if (itemId > 0 && itemCount > 0) AddReturnedItem(itemId, itemCount, inserter.itemInc, returnedItems);
                }
                #endregion
                #region Assembler Items
                var assemblerId = ed.assemblerId;
                if (assemblerId > 0)
                {
                    ref var assembler = ref factorySystem.assemblerPool[assemblerId];
                    if (assembler.recipeId > 0)
                    {
                        var products = assembler.recipeExecuteData.products;
                        var requires = assembler.recipeExecuteData.requires;
                        var requireCounts = assembler.recipeExecuteData.requireCounts;
                        for (var j = products.Length - 1; j >= 0; j--)
                        {
                            var product = products[j];
                            var produced = assembler.produced[j];
                            if (produced > 0) AddReturnedItem(product, produced, 0, returnedItems);
                        }
                        for (var j = requires.Length - 1; j >= 0; j--)
                        {
                            var require = requires[j];
                            var served = assembler.served[j];
                            var incServed = assembler.incServed[j];
                            if (incServed > served * 10) incServed = served * 10;
                            if (assembler.replicating) served += requireCounts[j];
                            if (served > 0) AddReturnedItem(require, served, incServed, returnedItems);
                        }
                    }
                }
                #endregion
                #region Fractionator Items
                var fractionatorId = ed.fractionatorId;
                if (fractionatorId > 0)
                {
                    ref var fractionator = ref factorySystem.fractionatorPool[fractionatorId];
                    var fluidId = fractionator.fluidId;
                    var fluidInputCount = fractionator.fluidInputCount;
                    if (fluidInputCount > 0) AddReturnedItem(fluidId, fluidInputCount, fractionator.fluidInputInc, returnedItems);
                    var fluidOutputCount = fractionator.fluidOutputCount;
                    if (fluidOutputCount > 0) AddReturnedItem(fluidId, fluidOutputCount, fractionator.fluidOutputInc, returnedItems);
                    var productOutputCount = fractionator.productOutputCount;
                    if (productOutputCount > 0) AddReturnedItem(fractionator.productId, productOutputCount, 0, returnedItems);
                }
                #endregion
                #region Ejector Items
                var ejectorId = ed.ejectorId;
                if (ejectorId > 0)
                {
                    ref var ejector = ref factorySystem.ejectorPool[ejectorId];
                    var bulletCount = ejector.bulletCount;
                    if (bulletCount > 0) AddReturnedItem(ejector.bulletId, bulletCount, ejector.bulletInc, returnedItems);
                }
                #endregion
                #region Silo Items
                var siloId = ed.siloId;
                if (siloId > 0)
                {
                    ref var silo = ref factorySystem.siloPool[siloId];
                    var itemCount = silo.bulletCount;
                    if (itemCount > 0) AddReturnedItem(silo.bulletId, itemCount, silo.bulletInc, returnedItems);
                }
                #endregion
                #region Lab Items
                var labId = ed.labId;
                if (labId > 0)
                {
                    ref var lab = ref factorySystem.labPool[labId];
                    if (lab.recipeId > 0)
                    {
                        var products = lab.recipeExecuteData.products;
                        var requires = lab.recipeExecuteData.requires;
                        var requireCounts = lab.recipeExecuteData.requireCounts;
                        for (var j = products.Length - 1; j >= 0; j--)
                        {
                            var produced = lab.produced[j];
                            if (produced > 0) AddReturnedItem(products[j], produced, 0, returnedItems);
                        }
                        for (var j = requires.Length - 1; j >= 0; j--)
                        {
                            var served = lab.served[j];
                            var incServed = lab.incServed[j];
                            if (incServed > served * 10) incServed = served * 10;
                            if (lab.replicating) served += requireCounts[j];
                            if (served > 0) AddReturnedItem(requires[j], served, incServed, returnedItems);
                        }
                    }
                    if (lab.researchMode && lab.matrixServed != null)
                    {
                        for (var j = lab.matrixServed.Length - 1; j >= 0; j--)
                        {
                            var served = lab.matrixServed[j] / 3600;
                            if (served > 0) AddReturnedItem(LabComponent.matrixIds[j], served, lab.matrixIncServed[j] / 3600, returnedItems);
                        }
                    }
                }
                #endregion
                #region Dispenser Items
                var dispenserId = ed.dispenserId;
                if (dispenserId > 0)
                {
                    var dispenser = planetTransport.dispenserPool[dispenserId];
                    var holdupPackage = dispenser.holdupPackage;
                    for (var j = holdupPackage.Length - 1; j >= 0; j--)
                    {
                        var count = holdupPackage[j].count;
                        if (count > 0) AddReturnedItem(holdupPackage[j].itemId, count, holdupPackage[j].inc, returnedItems);
                    }
                    var courierCount = dispenser.idleCourierCount + dispenser.workCourierCount;
                    if (courierCount > 0) AddReturnedItem((int)Common.KnownItemId.Bot, courierCount, 0, returnedItems);
                }
                #endregion
                #region Turret Items
                var turretId = ed.turretId;
                if (turretId > 0)
                {
                    ref var turret = ref defenseSystem.turrets.buffer[turretId];
                    var itemCount = turret.itemCount;
                    if (itemCount > 0) AddReturnedItem(turret.itemId, itemCount, turret.itemInc, returnedItems);
                }
                #endregion
                #region Battle Base Items
                var battleBaseId = ed.battleBaseId;
                if (battleBaseId > 0)
                {
                    ref var battleBase = ref defenseSystem.battleBases.buffer[battleBaseId];
                    var combatModule = battleBase.combatModule;
                    if (combatModule != null && combatModule.moduleFleets[0].fleetId <= 0)
                    {
                        var fighters = combatModule.moduleFleets[0].fighters;
                        for (var j = fighters.Length - 1; j >= 0; j--)
                        {
                            var fighterItemId = fighters[j].itemId;
                            var fighterCount = fighters[j].count;
                            if (fighterItemId > 0 && fighterCount > 0) AddReturnedItem(fighterItemId, fighterCount, 0, returnedItems);
                        }
                    }
                }
                #endregion
                #region Power Generator Items
                var powerGeneratorId = ed.powerGenId;
                if (powerGeneratorId > 0)
                {
                    ref var powerGen = ref powerSystem.genPool[powerGeneratorId];
                    if (powerGen.fuelId > 0 && powerGen.fuelCount > 0) AddReturnedItem(powerGen.fuelId, powerGen.fuelCount, powerGen.fuelInc, returnedItems);
                    if (powerGen.gamma)
                    {
                        var productId = powerGen.productId;
                        var productCount = (int)powerGen.productCount;
                        if (productId != 0 && productCount > 0) AddReturnedItem(productId, productCount, 0, returnedItems);
                        var catalystId = powerGen.catalystId;
                        if (catalystId != 0 && powerGen.catalystCount > 0) AddReturnedItem(catalystId, powerGen.catalystCount, powerGen.catalystInc, returnedItems);
                    }
                }
                #endregion
                #region Power Exchanger Items
                var powerExchangerId = ed.powerExcId;
                if (powerExchangerId > 0)
                {
                    ref var powerExchanger = ref powerSystem.excPool[powerExchangerId];
                    var emptyCount = (int)powerExchanger.emptyCount;
                    if (emptyCount > 0) AddReturnedItem(powerExchanger.emptyId, emptyCount, powerExchanger.emptyInc, returnedItems);
                    var fullCount = (int)powerExchanger.fullCount;
                    if (fullCount > 0) AddReturnedItem(powerExchanger.fullId, fullCount, powerExchanger.fullInc, returnedItems);
                }
                #endregion
                #region Spraycoater Items
                var spraycoaterId = ed.spraycoaterId;
                if (spraycoaterId > 0)
                {
                    ref var spraycoater = ref cargoTraffic.spraycoaterPool[spraycoaterId];
                    if (spraycoater.incItemId != 0 && spraycoater.incCount != 0)
                    {
                        var itemProto = LDB.items.Select(spraycoater.incItemId);
                        var count = spraycoater.incCount / itemProto.HpMax;
                        if (count != 0) AddReturnedItem(spraycoater.incItemId, count, 0, returnedItems);
                    }
                }
                #endregion
                #region Piler Items
                var pilerId = ed.pilerId;
                if (pilerId > 0)
                {
                    ref var piler = ref cargoTraffic.pilerPool[pilerId];
                    var cacheCargoStack = (int)piler.cacheCargoStack1;
                    if (cacheCargoStack > 0) AddReturnedItem(piler.cacheItemId1, cacheCargoStack, piler.cacheCargoInc1, returnedItems);
                    var cacheCargoStack2 = (int)piler.cacheCargoStack2;
                    if (cacheCargoStack2 > 0) AddReturnedItem(piler.cacheItemId2, cacheCargoStack2, piler.cacheCargoInc2, returnedItems);
                }
                #endregion
            }
            if (returnBeltAFactoryItems)
            {
                // Removed cargo slots have zero stack. Read live cargo directly, including slot zero.
                var container = factory.cargoContainer;
                for (var i = 0; i < container.cursor; i++)
                {
                    ref var cargo = ref container.cargoPool[i];
                    if (cargo.item > 0 && cargo.stack > 0) AddReturnedItem(cargo.item, cargo.stack, cargo.inc, returnedItems);
                }
            }
        }

        if (returnLogisticStorageItems)
        {
            var stationPool = factory.transport.stationPool;
            for (var i = factory.transport.stationCursor - 1; i > 0; i--)
            {
                var sc = stationPool[i];
                if (sc == null || sc.id != i) continue;
                for (var j = sc.storage.Length - 1; j >= 0; j--)
                {
                    var count = sc.storage[j].count;
                    if (count > 0) AddReturnedItem(sc.storage[j].itemId, count, sc.storage[j].inc, returnedItems);
                }
                var droneCount = sc.idleDroneCount + sc.workDroneCount;
                if (droneCount > 0) AddReturnedItem((int)Common.KnownItemId.Drone, droneCount, 0, returnedItems);
                var shipCount = sc.idleShipCount + sc.workShipCount;
                if (shipCount > 0) AddReturnedItem((int)Common.KnownItemId.Ship, shipCount, 0, returnedItems);
                var warperCount = sc.warperCount;
                if (warperCount > 0) AddReturnedItem((int)Common.KnownItemId.Warper, warperCount, 0, returnedItems);
            }
        }

        return returnedItems;
    }

    private static void ResetPlayerTargets(Player player, PlanetFactory factory, bool revertReform)
    {
        var astroId = factory.planet.astroId;
        var mecha = player.mecha;
        if (mecha.ammoHatredTarget.astroId == astroId) mecha.ammoHatredTarget.SetNull();
        if (mecha.laserHatredTarget.astroId == astroId) mecha.laserHatredTarget.SetNull();

        // A disabled fleet may still be returning. Its IDs belong to the old combat system.
        var ground = mecha.groundCombatModule;
        for (var i = ground.moduleFleets.Length - 1; i >= 0; i--)
        {
            ref var fleet = ref ground.moduleFleets[i];
            if (fleet.fleetId > 0 && fleet.fleetAstroId == astroId) ground.RemoveFleetDirectly(i);
        }

        var construction = mecha.constructionModule;
        construction.RecycleAllDrones(factory);
        factory.ExecuteDeferredCraftChange();
        construction.autoReconstructTargetTotalCount = 0;
        construction.buildTargetTotalCount = 0;
        construction.repairTargetTotalCount = 0;
        construction.autoReconstructTargets = null;
        construction.buildTargets = null;
        construction.repairTargets = null;
        construction.tmpTargets = null;
        construction.tmpTargetsHash = null;
        construction.checkItemCursor = 0;

        // Leave movement and vein mining orders in the queue.
        void CancelRemovedTarget(OrderNode order)
        {
            if (order == null) return;
            var miningVegetation = order.type == EOrderType.Mine && order.objType == EObjectType.Vegetable;
            if (order.type != EOrderType.Build && !(revertReform && miningVegetation)) return;
            order.type = EOrderType.Stop;
            order.objId = 0;
            order.objType = EObjectType.None;
        }

        var orders = player.orders;
        CancelRemovedTarget(orders.currentOrder);
        for (var i = 0; i < orders.orderCount; i++) CancelRemovedTarget(orders.orderQueue[i]);
    }

    private static void DisconnectTransport(PlanetTransport transport)
    {
        // Native removal cancels orders at the other station and in the player's delivery slots.
        // Storage has already been counted according to the refund option.
        for (var i = transport.stationCursor - 1; i > 0; i--)
        {
            if (transport.stationPool[i]?.id != i) continue;
            transport.ClearItems_Station(i);
            transport.RemoveStationComponent(i);
        }
        for (var i = transport.dispenserCursor - 1; i > 0; i--)
        {
            if (transport.dispenserPool[i]?.id == i) transport.RemoveDispenserComponent(i);
        }
    }

    private static void DetachRelays(PlanetData planet)
    {
        var hives = GameMain.spaceSector?.dfHives;
        if (hives == null) return;
        var astroId = planet.astroId;
        for (var hive = hives[planet.star.index]; hive != null; hive = hive.nextSibling)
        {
            var relays = hive.relays;
            if (relays?.buffer == null) continue;
            for (var i = relays.cursor - 1; i > 0; i--)
            {
                var relay = relays.buffer[i];
                if (relay == null || relay.id != i) continue;
                if (relay.searchAstroId == astroId) relay.ResetSearchStates();
                if (relay.dstMarkerAstroId == astroId) relay.ResetTargetedMarker();
                if (relay.targetAstroId != astroId) continue;

                // LeaveBase needs the original target to unlink a docked relay. It ignores incoming relays.
                if (relay.baseId > 0) hive.relayNeutralizedCounter++;
                relay.LeaveBase();
                if (relay.targetAstroId != astroId) continue;
                relay.targetAstroId = 0;
                relay.baseId = 0;
                relay.baseState = 0;
                relay.direction = -1;
            }
        }
    }

    private static void RemovePlanetCombatStats(PlanetFactory factory)
    {
        // Combat stats outlive the factory pools. Even a healed object writes back through its old ID.
        var skills = factory.skillSystem;
        var stats = skills.combatStats;
        var astroId = factory.planet.astroId;
        for (var i = stats.cursor - 1; i > 0; i--)
        {
            ref var stat = ref stats.buffer[i];
            if (stat.id != i || stat.originAstroId != astroId) continue;
            if ((ETargetType)stat.objectType is not (ETargetType.Entity or ETargetType.Craft or ETargetType.Enemy)) continue;
            if (stat.warningId > 0) factory.gameData.warningSystem.RemoveWarningData(stat.warningId);
            skills.OnRemovingSkillTarget(i, astroId, ETargetType.CombatStat);
            stats.Remove(i);
        }
    }

    private static void ClearObjectPools(PlanetFactory factory)
    {
        // In-flight projectiles can still index their old targets after the removal notification.
        // Keep the pools addressable with empty slots, as in a normal dismantle.
        static void Clear(Array pool) => Array.Clear(pool, 0, pool.Length);

        Clear(factory.entityPool);
        Clear(factory.entityAnimPool);
        Clear(factory.entitySignPool);
        Clear(factory.entityConnPool);
        Clear(factory.entityMutexs);
        Clear(factory.entityNeeds);
        factory.entityCursor = 1;
        factory.entityRecycleCursor = 0;
        Clear(factory.craftPool);
        Clear(factory.craftAnimPool);
        factory.craftCursor = 1;
        factory.craftRecycleCursor = 0;
        Clear(factory.prebuildPool);
        Clear(factory.prebuildConnPool);
        factory.prebuildCursor = 1;
        factory.prebuildRecycleCursor = 0;
        Clear(factory.enemyPool);
        Clear(factory.enemyAnimPool);
        factory.enemyCursor = 1;
        factory.enemyRecycleCursor = 0;
        Clear(factory.ruinPool);
        factory.ruinCursor = 1;
        factory.ruinRecycleCursor = 0;
    }

    private static void ReloadFactory(PlanetData planet)
    {
        planet.LoadFactory();
        // DSP drops a failed load from the queue without setting factoryLoaded.
        var queue = PlanetModelingManager.fctPlanetReqList;
        var pending = queue.Count + (PlanetModelingManager.currentFactingPlanet == null ? 0 : 1);
        var steps = pending * (PlanetModelingManager.RENDERING_BATCH + 1);
        for (var i = 0; i < steps && !planet.factoryLoaded; i++)
        {
            PlanetModelingManager.LoadingPlanetFactoryCoroutine();
        }
        if (planet.factoryLoaded) return;

        // Let the normal game loop finish a delayed load or retry a failed one once.
        UXAssist.Logger.LogWarning($"Factory reload for planet {planet.id} deferred to the game loop.");
        if (!planet.factoryLoading && !queue.Contains(planet)) planet.LoadFactory();
    }

    public static void BuildOrbitalCollectors()
    {
        var player = GameMain.mainPlayer;
        if (player == null) return;
        var planet = GameMain.localPlanet;
        if (planet is not { type: EPlanetType.Gas }) return;
        var countToBuild = OrbitalCollectorMaxBuildCount.Value;
        if (countToBuild == 0) countToBuild = -1;

        var factory = planet.factory;
        var stationPool = factory.transport.stationPool;
        var stationCursor = factory.transport.stationCursor;
        var entityPool = factory.entityPool;
        var pos = new Vector3(0f, 0f, planet.realRadius * 1.025f + 0.2f);
        var found = false;
        for (var i = stationCursor - 1; i > 0; i--)
        {
            if (stationPool[i] == null || stationPool[i].id != i) continue;
            ref var entity = ref entityPool[stationPool[i].entityId];
            pos = entity.pos;
            found = true;
            break;
        }
        var prebuildCursor = factory.prebuildCursor;
        var prebuildPool = factory.prebuildPool;
        if (!found)
        {
            for (var i = prebuildCursor - 1; i > 0; i--)
            {
                if (prebuildPool[i].id != i) continue;
                pos = prebuildPool[i].pos;
                break;
            }
        }

        var testPos = pos;
        var cellCount = PlanetGrid.DetermineLongitudeSegmentCount(0, factory.planet.aux.mainGrid.segment) * 5;
        var cellRad = Math.PI / cellCount;
        var distRadCount = 1;
        for (var i = 1; i <= cellCount; i++)
        {
            testPos = Maths.RotateLF(0.0, 1.0, 0.0, cellRad, testPos);
            if ((testPos - pos).sqrMagnitude < 14297f) continue;
            distRadCount = i;
            break;
        }
        for (var i = 0; i < cellCount && countToBuild != 0;)
        {
            /* Check for collision */
            var collide = false;
            for (var j = stationCursor - 1; j > 0; j--)
            {
                if (stationPool[j] == null || stationPool[j].id != j) continue;
                if ((entityPool[stationPool[j].entityId].pos - pos).sqrMagnitude >= 14297f) continue;
                collide = true;
                break;
            }
            for (var j = 1; j < prebuildCursor; j++)
            {
                if (prebuildPool[j].id != j) continue;
                if ((prebuildPool[j].pos - pos).sqrMagnitude >= 14297f) continue;
                collide = true;
                break;
            }
            if (collide)
            {
                /* rotate for a small cell on sphere */
                pos = Maths.RotateLF(0.0, 1.0, 0.0, cellRad, pos);
                i++;
                continue;
            }

            if (player.inhandItemId == OrbitalCollectorItemId && player.inhandItemCount > 0)
            {
                player.UseHandItems(1, out var _);
            }
            else
            {
                var count = 1;
                var itemId = OrbitalCollectorItemId;
                player.package.TakeTailItems(ref itemId, ref count, out var _);
                if (count == 0) break;
            }

            var rot = Maths.SphericalRotation(pos, 0f);
            var prebuild = new PrebuildData
            {
                protoId = 2105,
                modelIndex = 117,
                pos = pos,
                pos2 = pos,
                rot = rot,
                rot2 = rot,
                pickOffset = 0,
                insertOffset = 0,
                recipeId = 0,
                filterId = 0,
                paramCount = 0
            };
            factory.AddPrebuildDataWithComponents(prebuild);
            prebuildCursor = factory.prebuildCursor;
            if (countToBuild > 0) countToBuild--;
            /* rotate for minimal distance for next OC on sphere */
            pos = Maths.RotateLF(0.0, 1.0, 0.0, cellRad * distRadCount, pos);
            i += distRadCount;
        }
    }
}
