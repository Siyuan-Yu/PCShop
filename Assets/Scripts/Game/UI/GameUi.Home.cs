using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>
    /// 家里和家具相关的界面：床 / 衣柜 / 电饭锅窗口、“我的”信息菜单、网购、家具城、农贸市场、摆放模式面板、头顶的“可交互”提示。
    /// </summary>
    public sealed partial class GameUi
    {
        // ---------- 屋内小窗口 ----------

        /// <summary>在出租屋里打开的小窗口：不会离开屋子，关掉就回到屋里。</summary>
        private void OpenRoomWindow(string title, float w, float h, System.Action<Window> build,
            bool allowDuringOpeningMeal = false, bool scrollContent = true, bool fitContent = false)
        {
            OpenWindow(title, w, h, win =>
            {
                if (!_ctrl.InHome)
                {
                    win.Close();
                    return;
                }
                build(win);

            }, true, true, scrollContent: scrollContent, allowDuringOpeningMeal: allowDuringOpeningMeal,
                fitContent: fitContent);
        }

        public void OpenBedWindow()
        {
            if (!S.CanSleepAt(S.CurrentPlace)) return;
            bool showHelp = false;
            // 确认锁属于本次打开的窗口，重建内容也不能再次执行睡眠。
            bool sleepConfirmed = false;
            if (S.OpeningTomorrow != null && S.Clock.MinuteOfDay < 16 * 60)
                _wakeMinute = (S.Clock.MinuteOfDay + 480) % 1440;
            OpenWindow("睡觉", 620, 410, w =>
            {
                if (!S.CanSleepAt(S.CurrentPlace)) { w.Close(); return; }
                w.TimeStatusOverride = GameText.Format("当前 {0}", Ui.Hm(S.Clock.MinuteOfDay));
                RefreshWindowHeader(w);
                BuildBed(w, showHelp, () => { showHelp = !showHelp; w.Rebuild(); }, sleep =>
                {
                    if (sleepConfirmed) return;
                    sleepConfirmed = true;
                    foreach (var button in w.Content.GetComponentsInChildren<Button>(true))
                        button.interactable = false;
                    void FinishBedWindow(bool slept)
                    {
                        if (w.Closed) return;
                        if (slept) w.Close();
                        else
                        {
                            sleepConfirmed = false;
                            w.Rebuild();
                        }
                    }
                    if (CanAnimateUi) _ctrl.StartCoroutine(PlaySleepTransition(sleep, FinishBedWindow));
                    else FinishBedWindow(sleep());
                });
            });
        }

        private Window _sleepTransition;
        internal bool ResidenceSleepTransitionActive => _sleepTransition is { Closed: false };

        internal void OnResidenceSleepFinished(long duration)
        {
            // Manual sleep already owns the fade and wake-up sequence.
            if (CanAnimateUi && _sleepTransition?.Closed != false)
                _ctrl.StartCoroutine(PlaySleepTransition(null, null, duration));
        }

        internal bool TryPlayFatigueWakeUp(long duration, Action showResult)
        {
            if (!CanAnimateUi || duration <= 0 || S.IsGameOver || !S.CanSleepAt(S.CurrentPlace)) return false;
            _ctrl.StartCoroutine(PlaySleepTransition(null, null, duration, fatigueRecovery: true, afterWake: showResult));
            return true;
        }

        private IEnumerator PlaySleepTransition(Func<bool> sleep, Action<bool> finishBedWindow,
            long completedDuration = 0, bool fatigueRecovery = false, Action afterWake = null)
        {
            var session = S;
            var residence = session.CurrentPlace;
            HomeRoomView wakingRoom = null;
            var transition = OpenWindow("睡眠转场", 0, 0, _ => { }, closable: false,
                onClosed: () =>
                {
                    _sleepTransition = null;
                    wakingRoom?.FinishWakeUp();
                }, scrollContent: false,
                allowDuringOpeningMeal: true, showTitleBar: false, fullScreen: true, animateOpen: false);
            _sleepTransition = transition;

            bool slept = false;
            bool finishedWake = false;
            bool TransitionActive() => !transition.Closed && S == session;
            void FinishBedWindow()
            {
                var finish = finishBedWindow;
                finishBedWindow = null;
                finish?.Invoke(slept);
            }

            try
            {
                // Keep the fade above any notifications raised while advancing to the wake time.
                var screen = transition.Root;
                screen.SetParent(_tipCanvas.transform, false);
                screen.Fill();
                var fade = screen.gameObject.AddComponent<CanvasGroup>();
                var wake = Ui.Label(screen, "", 34, TextAnchor.MiddleCenter, Ui.ChromeInk);
                wake.rectTransform.Anchor(.1f, .5f, .9f, .5f, 0, -54, 0, -54);

                if (fatigueRecovery)
                {
                    screen.GetComponent<Image>().color = Color.black;
                    // Let the controller sync the destination room while the screen is covered.
                    yield return null;
                }
                else
                {
                    var closeEyes = new UiReveal();
                    closeEyes.Add(screen, 0, .18f, progress => fade.alpha = progress);
                    yield return closeEyes.Play();
                }
                if (!TransitionActive()) yield break;

                long duration = completedDuration;
                if (sleep != null)
                {
                    long start = session.Clock.Now.TotalMinutes;
                    slept = sleep();
                    while (session.IsTimeAdvancing && session.TimeAdvanceError == null && TransitionActive())
                        yield return null;
                    if (!TransitionActive() || session.TimeAdvanceError != null) yield break;
                    FinishBedWindow();
                    if (!TransitionActive()) yield break;
                    if (slept) duration = session.Clock.Now.TotalMinutes - start;
                }

                if (duration > 0 && session.CurrentPlace == residence && !session.IsGameOver)
                {
                    wakingRoom = _ctrl.BeginResidenceWakeUp();
                    SoundFx.Play(Sfx.WakeUp);
                    string wakeTime = GameText.Format("醒来 · {0}", Ui.Hm(session.Clock.MinuteOfDay));
                    string elapsed = GameText.Format(fatigueRecovery ? "休息了 {0}" : "睡了 {0}", SleepDurationText(duration));
                    wake.text = $"<b>{wakeTime}</b>\n<size=22>{elapsed}</size>";
                    yield return new WaitForSecondsRealtime(.75f);
                    if (!TransitionActive()) yield break;
                }

                var openEyes = new UiReveal();
                openEyes.Add(screen, 0, .28f, progress => fade.alpha = 1f - progress);
                yield return openEyes.Play();
                if (wakingRoom != null)
                {
                    const float standUpSeconds = 1.85f;
                    float start = Time.unscaledTime;
                    while (TransitionActive() && session.CurrentPlace == residence && !session.IsGameOver)
                    {
                        float progress = Mathf.Clamp01((Time.unscaledTime - start) / standUpSeconds);
                        wakingRoom.SetWakeUpProgress(progress);
                        if (progress >= 1f) break;
                        yield return null;
                    }
                }
                finishedWake = TransitionActive();
            }
            finally
            {
                transition.Close();
                if (S == session)
                {
                    FinishBedWindow();
                    if (finishedWake) afterWake?.Invoke();
                }
            }
        }

        public void OpenStorageWindow()
        {
            if((S.CurrentPlace!=S.Home && !S.HasSecondaryResidenceWarehouse)||!S.HasWarehouseHere){Toast(GameText.Translate("这里还没摆纸箱，摆一个纸箱后才能使用后仓。"));return;}
            SoundFx.Play(Sfx.BoxOpen);
            OpenBackpackPanel();
        }

        private string _boxSel, _boxSide;

        private static readonly Stock NoParts = new Stock(0);

        private System.Collections.Generic.List<BagStack> CollectBox()
        {
            if(!S.InPlayerShop)return CollectStacks(S.WarehouseBagHere,S.WarehousePartsHere);
            var result=CollectStacks(S.ShopLocker,S.PlayerShop.Stock);
            foreach (var stack in result)
                stack.StoreInventory = stack.Key.StartsWith("part:");
            foreach(var line in S.PlayerShop.Stock.GoodsLines())
            {
                var product=Gifts.Get(line.Key);double kg=product.WeightKg*line.Value;
                var batches=S.PlayerShop.Stock.GoodsLots.Where(b=>b.Id==line.Key&&b.Count>0)
                    .Select(b=>new FoodBatch{Id=b.Id,Name=product.Name,Count=b.Count,ExpireDay=b.ExpireDay,Chilled=b.Chilled}).ToArray();
                result.Add(new BagStack{Key="stockgift:"+line.Key,Name=product.Name,Kind="本店商品库存（含已陈列商品）",Count=line.Value,Kg=kg,StoreInventory=true,
                    Space=kg/Backpack.KgPerSpace,Color=new Color(.70f,.52f,.18f),Batches=batches.Length==0?null:batches});
            }
            return result;
        }

        private System.Collections.Generic.List<BagStack> CollectTemp() =>
            S.InPlayerShop ? CollectStacks(S.ShopTemp, NoParts) : CollectStacks(S.HomeTemp, S.HomeTempParts);

        /// <summary>店里的后仓（走到后仓前按 F，或右侧面板“库存”页、背包里打开）：吃的、礼品等放这里，配件放进来直接上货架。</summary>
        public void OpenShopLockerWindow()
        {
            if(!S.InPlayerShop||!S.HasWarehouseHere){Toast(GameText.Translate("这里还没摆纸箱，摆一个纸箱后才能使用后仓。"));return;}
            OpenBackpackPanel();
        }

        /// <summary>后仓窗口：临时存放到期持续提示，但可关闭后继续处理其他事务。</summary>
        private Window OpenBoxWindow()
        {
            _boxSel = null;
            _boxSide = null;
            var place=S.CurrentPlace;
            return OpenWindow("背包与后仓", 1360, 880, win =>
            {
                if (!S.HasWarehouseHere||S.CurrentPlace!=place)
                {
                    win.Close();
                    return;
                }
                win.Closable = true;
                BuildQuestItems(win);
                BuildStorage(win);
            },scrollContent:false);
        }

        /// <summary>临时存放还能放多久（“2 天 5 小时” / “40 分钟”）。</summary>
        private static string TempLeftText(long minutes)
        {
            long d = minutes / 1440, h = minutes % 1440 / 60;
            return d > 0 ? GameText.Format("{0} 天",d) + (h > 0 ? " " + GameText.Format("{0} 小时",h) : "")
                : h > 0 ? GameText.Format("{0} 小时",h) : GameText.Format("{0} 分钟",System.Math.Max(1,minutes));
        }

        /// <summary>
        /// 同一套 B / F 界面：背包和房间内的共享后仓并排。
        /// 点一格选中，再放进去 / 拿出来。
        /// </summary>
        private void BuildStorage(Window w)
        {
            bool shop = S.InPlayerShop;
            var columns = Ui.Row(w.Content, 320, 12);
            var columnSize = columns.GetComponent<LayoutElement>();
            columnSize.flexibleHeight = 1;
            var backpack = StorageWell(columns, "BackpackWell");
            var storage = StorageWell(columns, "WarehouseWell");
            Line(backpack, GameText.Format("背包 · {0:0.##} / {1:0.##} 千克", S.CarriedKg, S.CarryLimitKg), 19).name="WarehouseBagHeading";
            var bagStacks=CollectBag(includeQuestPages: true);
            var bagGrid=BagGrid(backpack,bagStacks,Mathf.CeilToInt((float)S.CurrentVehicle.CargoCapacity),_boxSide=="bag"?_boxSel:null,key=>
            {_boxSide="bag";_boxSel=key;w.Rebuild();},-1, columns: 7);
            bagGrid.parent.parent.name="WarehouseBackpackGrid";

            bool otherResidence = S.HasSecondaryResidenceWarehouse;
            string warehouse = shop ? GameText.Translate("本店后仓与商品库存")
                : otherResidence ? GameText.Format("{0} · 后仓", GameText.Translate(S.PlaceTitle(S.CurrentPlace))) : GameText.Translate("家中后仓");
            Line(storage, warehouse + (shop ? "" : " · " + GameText.Translate("容量不限")), 19).name="WarehouseStoreHeading";
            var boxStacks=CollectBox();
            var boxGrid=BagGrid(storage,boxStacks,7,_boxSide=="box"?_boxSel:null,key=>
            {_boxSide="box";_boxSel=key;w.Rebuild();},-1,true, columns: 7);
            boxGrid.parent.parent.name="WarehouseStoredGrid";

            bool hasTemp = S.HasTempHere;
            var tempStacks = hasTemp ? CollectTemp() : new System.Collections.Generic.List<BagStack>();
            if (hasTemp)
            {
                Line(w.Content, S.TempDueHere
                    ? GameText.Format("临时存放 {0:0.##} 千克 · 已超过 {1} 天，请尽快整理。",S.TempKgHere,GameSession.TempKeepDays)
                    : GameText.Format("临时存放 {0:0.##} 千克 · 还能放 {1}，到期会提醒整理。",S.TempKgHere,TempLeftText(S.TempMinutesLeftHere)), 17, Ui.Warn);
                BagGrid(w.Content, tempStacks, 0, _boxSide == "temp" ? _boxSel : null, key =>
                {
                    _boxSide = "temp";
                    _boxSel = key;
                    w.Rebuild();
                }, 100);
                RectTransform tempBar = Ui.Row(w.Content, 40, 8);
                Ui.Size(Ui.Button(tempBar, GameText.Translate("能放的都放进后仓"), () => { S.TempFillBox(); w.Rebuild(); }, 15, Ui.ButtonHot), 170);
                Ui.Size(Ui.Button(tempBar, GameText.Translate("打电话叫货车搬走…"), OpenTruckWindow, 15, Ui.ButtonBg), 170);
                double discardableKg = tempStacks.Where(item => !IsHonorFurnitureKey(item.Key)).Sum(item => item.Kg);
                bool canDiscard = tempStacks.Any(item => !IsHonorFurnitureKey(item.Key));
                string discardCopy = tempStacks.Any(item => IsHonorFurnitureKey(item.Key)) ? "丢弃其他临时存放物品，保留荣誉家具。"
                    : GameText.Format("临时存放里 {0:0.##} 千克东西都扔掉，不退钱。", discardableKg);
                Ui.Size(Ui.Button(tempBar, GameText.Translate("全部扔掉…"), () => ConfirmAction("全部扔掉", GameText.Translate(discardCopy), "扔掉", () =>
                {
                    S.TempDiscardAll();
                    w.Rebuild();
                }, danger: true), 15, Ui.ButtonDanger, canDiscard).Tip(canDiscard ? null : GameText.Translate("荣誉家具不可丢弃。")), 120);
            }

            var side = _boxSide == "temp" ? tempStacks : _boxSide == "box" ? boxStacks : bagStacks;
            BagStack pick = side.FirstOrDefault(s => s.Key == _boxSel);
            var tools=Ui.Row(w.Content,40);
            Ui.Size(Ui.Button(tools,GameText.Translate("全部入库（保留即食食物）"),() =>
            {
                if (S.StoreBackpackInWarehouse() && shop) _ctrl.Interior?.PlayStockBox();
                _boxSel = null;
                w.Rebuild();
                if (shop) RebuildDock();
            },17,Ui.ButtonHot,S.CanStoreBackpackInWarehouse),-1,-1,1);
            if(S.CanOpenFridge)Ui.Size(Ui.Button(tools,GameText.Translate("打开冰箱"),()=>OpenFridgeWindow(),17),160);
            if(_boxSide=="bag"&&pick!=null)
            {
                string selected=pick.Key;
                if(selected.StartsWith("lunch:"))Ui.Size(Ui.Button(tools,GameText.Translate("吃 / 喝一份"),()=>{S.EatLunchboxNow(selected.Substring(6));w.Rebuild();},17),150);
                else if(selected.StartsWith("gift:")&&GameSession.IsEdibleGift(selected.Substring(5)))
                    Ui.Size(Ui.Button(tools,GameText.Translate("吃 / 喝一份"),()=>{S.ConsumeGift(selected.Substring(5));w.Rebuild();},17),150);
                else BuildLifeItemAction(w, tools, selected);
            }
            RectTransform bottom = Ui.Row(w.Content, 50);
            if (pick == null)
            {
                Ui.Size(Ui.Label(bottom, GameText.Translate("点一格看详情。"), 16, TextAnchor.MiddleLeft, Ui.Dim), -1, -1, 1);
                return;
            }
            Ui.Size(Ui.Label(bottom, GameText.Format("<b>{0}</b> ×{1}　{2:0.##} 千克", GameText.Translate(pick.Name), pick.Count, pick.Kg), 17), shop && pick.Key.StartsWith("gift:") ? 220 : 300, -1, 1);
            string key = pick.Key;
            bottom.name="StorageActions_"+_boxSide+"_"+key;
            if (key.StartsWith("quest-page:")) return;
            int n = pick.Count;
            bool rice = key == "rice";
            string unit = rice ? "千克" : "份";
            if (_boxSide != "bag" && key.StartsWith("furn:"))
            {
                string fid = key.Substring(5);
                Ui.Size(Ui.Button(bottom, GameText.Translate("摆出来"), () => PlaceFromStorage(shop, fid), 16, Ui.ButtonBg), 90);
            }
            if (_boxSide == "temp")
            {
                bool toShelf = shop && key.StartsWith("part:");
                HoldButton(w, bottom, "放进后仓", Ui.ButtonBg, n, unit, c => S.MoveTemp(key, (int)c, "box"), 110);
                HoldButton(w, bottom, "拿进背包", Ui.ButtonBg, n, unit, c => S.MoveTemp(key, (int)c, "bag"), 110);
                if (!IsHonorFurnitureKey(key))
                    HoldButton(w, bottom, "扔掉", Ui.Warn, n, unit, c => S.MoveTemp(key, (int)c, "trash"), 80);
            }
            else if (_boxSide == "box")
            {
                if(key.StartsWith("stockgift:"))
                {
                    string id=key.Substring(10);
                    Ui.Size(Ui.Button(bottom,GameText.Translate("拿一件"),()=>{S.TakeShopGoodsIntoBag(id,1);w.Rebuild();RebuildDock();},16,Ui.ButtonBg),100);
                    Ui.Size(Ui.Button(bottom,GameText.Translate("全拿出来"),()=>{S.TakeShopGoodsIntoBag(id,n);w.Rebuild();RebuildDock();},16),110);
                    return;
                }
                Ui.Size(Ui.Button(bottom, GameText.Translate(rice ? "拿 1 千克" : "拿一份"), () => { S.TakeFromBox(key); w.Rebuild(); }, 16, Ui.ButtonBg), 100);
                Ui.Size(Ui.Button(bottom, GameText.Translate("全拿出来"), () => { S.TakeFromBox(key, n); w.Rebuild(); }, 16, Ui.ButtonBg), 110);
                if (shop && key.StartsWith("gift:"))
                {
                    string gid = key.Substring(5);
                    Ui.Size(Ui.Button(bottom, GameText.Translate("上架卖"), () => ListBoxGoods(w, gid, 1), 16, Ui.ButtonBg), 80);
                    Ui.Size(Ui.Button(bottom, GameText.Translate("全上架"), () => ListBoxGoods(w, gid, n), 16, Ui.ButtonBg), 80);
                }
            }
            else
            {
                bool toShelf = shop && key.StartsWith("part:");
                Ui.Size(Ui.Button(bottom, GameText.Translate(toShelf ? "上货架一件" : rice ? "放 1 千克" : "放一份"), () => StoreBoxItem(w, key, 1, shop), 16, Ui.ButtonBg), 100);
                Ui.Size(Ui.Button(bottom, GameText.Translate(toShelf ? "全上货架" : "全放进去"), () => StoreBoxItem(w, key, n, shop), 16, Ui.ButtonBg), 120);
                if (shop && key.StartsWith("gift:"))
                {
                    string gid = key.Substring(5);
                    Ui.Size(Ui.Button(bottom, GameText.Translate("上架卖"), () => ListBoxGoods(w, gid, 1), 16, Ui.ButtonBg), 80);
                    Ui.Size(Ui.Button(bottom, GameText.Translate("全上架"), () => ListBoxGoods(w, gid, n), 16, Ui.ButtonBg), 80);
                }
            }
        }

        private void StoreBoxItem(Window window, string key, int count, bool shop)
        {
            if (S.StoreInBox(key, count) && shop) _ctrl.Interior?.PlayStockBox();
            window.Rebuild();
        }

        private void ListBoxGoods(Window window, string goodsId, int count)
        {
            if (S.ListGoods(goodsId, count)) _ctrl.Interior?.PlayStockBox(goodsId);
            window.Rebuild();
        }

        // ---------- 背包 ----------

        /// <summary>顶栏“背包”：身上带着什么、有多重、还能背多少。</summary>
        private Window _backpackWin;

        /// <summary>按 B：背包开着就关，没开就开（别的窗口开着时不理）。</summary>
        public void ToggleBackpack()
        {
            if (_backpackWin != null && !_backpackWin.Closed)
            {
                _backpackWin.Close();
                _backpackWin = null;
                return;
            }
            if (AnyModalOpen) return;
            OpenBackpackPanel();
        }

        /// <summary>背包里的一叠东西（占若干格）。</summary>
        private sealed class BagStack
        {
            public string Key, Name, Kind, Portrait;
            public int Count;
            public double Kg, Space;
            public Color Color;
            public FoodBatch[] Batches;
            public bool StoreInventory;
        }

        private string _bagSel;
        private const int BagColumns = 8;

        private System.Collections.Generic.List<BagStack> CollectBag(bool includeQuestPages = false)
        {
            var stacks = CollectStacks(S.Backpack, S.Cargo);
            if (!includeQuestPages) return stacks;

            foreach (var item in S.CarriedMarketFinds)
            {
                double kg = GameSession.UsedWeight(item);
                stacks.Add(new BagStack
                {
                    Key = "market-find:" + item.Id, Name = LocalizedUsedItemName(item),
                    Portrait = GameSession.UsedItemPortrait(item),
                    Kind = GameText.Format("{0} · 参考价 ¥{1:N0} · 可带到自家的二手店入库",GameText.Translate(GameSession.UsedConditionName(item)),GameSession.UsedValue(item)),
                    Count = 1, Kg = kg, Space = kg / Backpack.KgPerSpace, Color = Ui.Accent
                });
            }
            for (int i = 0; i < 3; i++)
            {
                if (!S.CommunityHasPiece(i)) continue;
                stacks.Add(new BagStack
                {
                    Key = "quest-page:" + i,
                    Name = GameSession.CommunityPieceName(i),
                    Kind = "主线图页，集齐后交给唐蔚。",
                    Count = 1,
                    Color = new Color(.52f, .40f, .18f)
                });
            }
            return stacks;
        }

        /// <summary>背包 / 后仓里的东西摊成一叠一叠（配件、米菜、饭盒、礼品、家具）。</summary>
        private static System.Collections.Generic.List<BagStack> CollectStacks(Backpack bag, Stock parts)
        {
            var l = new System.Collections.Generic.List<BagStack>();
            foreach (StockLine s in parts.Lines())
            {
                double space = Stock.SpaceOf(s.Part, s.Count);
                l.Add(new BagStack
                {
                    Key = "part:" + s.Part.Id, Name = s.Part.Name, Kind = "进货的配件",
                    Count = s.Count, Space = space, Kg = space * Backpack.KgPerSpace, Color = new Color(0.20f, 0.45f, 0.62f),
                });
            }
            if (bag.Food.RiceKg > 0)
                l.Add(new BagStack { Key = "rice", Name = "大米（千克）", Kind = "买的米和菜", Count = (int)System.Math.Ceiling(bag.Food.RiceKg), Kg = bag.Food.RiceKg * 1.0, Space = bag.Food.RiceKg * 1.0 / Backpack.KgPerSpace, Color = new Color(0.30f, 0.55f, 0.30f) });
            foreach (var g in bag.Food.Ingredient.GroupBy(b => b.Id))
            {
                int n = g.Sum(b => b.Count);
                double kg = n * Backpack.IngredientKg(g.Key);
                l.Add(new BagStack { Key = "ing:" + g.Key, Name = string.IsNullOrWhiteSpace(g.First().Name) ? Ingredients.Get(g.Key)?.Name ?? g.Key ?? "食材" : g.First().Name, Kind = "食材", Count = n, Kg = kg, Space = kg / Backpack.KgPerSpace, Color = new Color(0.30f, 0.55f, 0.30f) });
            }
            foreach (var meal in bag.Food.Packed.GroupBy(b => b.Id))
            {
                int n = meal.Sum(b => b.Count);
                double kg = n * FoodBatch.WeightOf(meal.Key);
                Color color = meal.Key == "veg" ? new Color(0.3f, 0.55f, 0.3f) : meal.Key == "pork" ? new Color(0.62f, 0.35f, 0.28f) : new Color(0.62f, 0.55f, 0.35f);
                l.Add(new BagStack { Key = "lunch:" + meal.Key, Name = meal.First().Name, Batches = meal.ToArray(), Kind = (FastFoodCatalog.Packed(meal.Key)?.Drink == true ? "饮料 · 饱腹 +" : "即食食物 · 饱腹 +") + meal.First().Hunger.ToString("0.##") + " · " + GameSession.MealEffects(meal.Key) + " · 最早到期：第 " + meal.Min(b => b.ExpireDay) + " 天", Count = n, Kg = kg, Space = kg / Backpack.KgPerSpace, Color = color });
            }
            foreach (var kv in bag.GiftLines)
            {
                GiftDef gd = Gifts.Get(kv.Key);
                double kg = gd.WeightKg * kv.Value;
                l.Add(new BagStack { Key = "gift:" + kv.Key, Name = gd.Name, Kind = GameSession.IsEdibleGift(gd.Id) ? "可食用 · " + GameSession.GiftEffects(gd.Id) : "礼品", Count = kv.Value, Kg = kg, Space = kg / Backpack.KgPerSpace, Color = new Color(0.70f, 0.52f, 0.18f) });
            }
            foreach (var kv in bag.FurnitureLines)
            {
                FurnitureDef fd = FurnitureCatalog.Get(kv.Key);
                double kg = fd.WeightKg * kv.Value;
                l.Add(new BagStack { Key = "furn:" + kv.Key, Name = fd.Name, Kind = "背着的家具（回家或回店里放进家具背包）", Count = kv.Value, Kg = kg, Space = kg / Backpack.KgPerSpace, Color = new Color(0.50f, 0.34f, 0.24f) });
            }
            return l;
        }

        private static string ShortName(string name)
        {
            int p = name.IndexOf('（');
            if (p > 0) name = name.Substring(0, p);
            return name.Length > 5 ? name.Substring(0, 5) : name;
        }


        /// <summary>一格一格的背包格子：8 列，一叠东西占几格就画几格。</summary>
        private static RectTransform StorageWell(Transform parent, string name)
        {
            var panel = Ui.Size(Ui.FlatPanel(parent, name, Ui.FlatBand), 0, -1, 1);
            panel.raycastTarget = false;
            Ui.VList(panel.rectTransform, 5, 8);
            return panel.rectTransform;
        }

        private RectTransform BagGrid(Transform parent, System.Collections.Generic.List<BagStack> stacks, int capacity, string selKey,
            System.Action<string> onPick, float height, bool compact = false, int columns = BagColumns)
        {
            var cells = new System.Collections.Generic.List<(BagStack st, int n, int? expiry)>();
            int used = 0;
            foreach (BagStack st in stacks)
            {
                var batches = st.Batches == null
                    ? new[] { (day: (int?)null, count: st.Count) }
                    : st.Batches.Where(batch => batch.Count > 0).GroupBy(batch => batch.ExpireDay).OrderBy(group => group.Key)
                        .Select(group => (day: (int?)group.Key, count: group.Sum(batch => batch.Count))).ToArray();
                foreach (var batch in batches)
                {
                    int c = compact?1:Mathf.Max(1, Mathf.CeilToInt((float)(st.Space * batch.count / st.Count - 1e-6)));
                    int left = batch.count;
                    for (int i = 0; i < c; i++)
                    {
                        int n = Mathf.CeilToInt(left / (float)(c - i));
                        left -= n;
                        cells.Add((st, n, batch.day));
                    }
                    used += c;
                }
            }
            int total = Mathf.Max(capacity, used);
            total = (total + columns - 1) / columns * columns;

            RectTransform grid = Ui.Scroll(parent, height);
            if(height<0)
            {
                var area=Ui.Size(grid.parent.parent).GetComponent<LayoutElement>();
                area.minHeight=110;area.flexibleHeight=1;
            }
            for (int r = 0; r < total / columns; r++)
            {
                RectTransform row = Ui.Row(grid, 82, 6);
                for (int c = 0; c < columns; c++)
                {
                    int idx = r * columns + c;
                    if (idx < cells.Count)
                    {
                        BagStack st = cells[idx].st;
                        bool sel = st.Key == selKey;
                        Color bg = sel ? Ui.SelectedButton(true) : Ui.FlatWell;
                        int count = cells[idx].n;
                        int? expiry = cells[idx].expiry >= 0 ? cells[idx].expiry : null;
                        string itemName = GameText.Translate(st.Name);
                        bool compactName = MenuLocalization.Current == GameLanguage.Chinese || MenuLocalization.Current == GameLanguage.TraditionalChinese;
                        string shortName = compactName ? ShortName(itemName) : itemName;
                        var cell = Ui.Size(Ui.Button(row, shortName, () => onPick(st.Key), 14, bg), 80, 80);
                        cell.name="BagItem_"+st.Key;
                        Ui.FlatBorder(cell.image, sel ? Ui.SelectionEdge : Ui.FlatWellEdge, sel ? 2 : 1);
                        var title = cell.GetComponentInChildren<Text>();
                        title.fontStyle = FontStyle.Bold;
                        title.resizeTextForBestFit = true;
                        title.resizeTextMinSize = 11;
                        title.resizeTextMaxSize = 14;
                        title.verticalOverflow = VerticalWrapMode.Truncate;
                        float band = expiry.HasValue ? .2f : .02f;
                        float nameHeight = compactName ? .21f : .33f;
                        title.rectTransform.Anchor(0, band, 1, band + nameHeight, 2, 0, 2, 0);
                        FillItemPortrait(cell.transform, st.Portrait ?? st.Key).Anchor(.18f, band + nameHeight, .82f, .98f);
                        string amount = st.Key == "rice" ? $"{st.Kg * count / st.Count:0.##}kg" : count > 0 ? $"×{count}" : "…";
                        var quantity = Ui.FlatPanel(cell.transform, "BagQuantity", Ui.PanelBg, Ui.FlatWellEdge);
                        quantity.raycastTarget = false;
                        float badgeWidth = Mathf.Clamp(7 * amount.Length + 8, 24, st.StoreInventory ? 46 : 72);
                        quantity.rectTransform.Anchor(1, 1, 1, 1, -badgeWidth - 2, -21, 2, 2);
                        var badge = Ui.Label(quantity.transform, amount, 14, TextAnchor.MiddleCenter, Ui.Accent);
                        badge.fontStyle = FontStyle.Bold;
                        badge.resizeTextForBestFit = true;
                        badge.resizeTextMinSize = 15;
                        badge.resizeTextMaxSize = 15;
                        badge.horizontalOverflow = HorizontalWrapMode.Overflow;
                        badge.rectTransform.Fill(1);
                        if (st.StoreInventory)
                        {
                            var inventory = Ui.FlatPanel(cell.transform, "BagStoreInventory", Ui.PanelBg, Ui.FlatWellEdge);
                            inventory.raycastTarget = false;
                            inventory.rectTransform.Anchor(0, 1, 0, 1, 2, -21, -36, 2);
                            Ui.Label(inventory.transform, GameText.Translate("商品"), 11, TextAnchor.MiddleCenter, Ui.Accent).rectTransform.Fill(1);
                        }
                        cell.Tip(st.StoreInventory ? itemName + "\n" + GameText.Translate("本店商品库存（含货架陈列）") : itemName);
                        AddFoodExpiry(cell, st.Key, expiry);
                    }
                    else
                    {
                        bool beyond = idx >= capacity;
                        Color fill = beyond ? Ui.PanelBg2 : Ui.FlatBand;
                        Image empty = Ui.FlatPanel(row, "Empty", fill, Ui.FlatWellEdge);
                        Ui.Size(empty, 80, 80);
                        if (beyond)
                            Ui.Label(empty.transform, "—", 18, TextAnchor.MiddleCenter, Ui.Dim).rectTransform.Fill();
                    }
                }
            }
            return grid;
        }

        /// <summary>顶栏“背包”（B）：一格一格的格子，1 格 = 2 千克，格子数就是载具的载货容量。</summary>
        public void OpenBackpackPanel()
        {
            if(_backpackWin!=null&&!_backpackWin.Closed)return;
            if(S.HasWarehouseHere){_backpackWin=OpenBoxWindow();return;}
            _bagSel = null;
            _backpackWin = OpenWindow("背包", 760, 700, w =>
            {
                BuildQuestItems(w);
                double carried = S.CarriedKg, limit = S.CarryLimitKg;
                bool heavy = carried > limit * 0.85;
                Line(w.Content, $"{S.CurrentVehicle.Name}　负重 {carried:0.##}/{limit:0.##} 千克", 17, heavy ? Ui.Warn : Ui.Dim)
                    .Tip($"1 格 = {Backpack.KgPerSpace:0.##} 千克。\n营养 {S.Player.Nutrition:0.##}/100 · 心情 {S.Player.Mood:0.##}/100。\n选中饭菜后可吃指定饭菜；每天 12:00、18:30 或饱腹低于 25 时自动进餐，先吃最早到期的。\n摆有纸箱的家或店里，按 B 使用后仓。");
                Ui.Bar(w.Content, (float)(limit <= 0 ? 0 : carried / limit), heavy ? Ui.Warn : Ui.Accent, 700, 10);
                if (S.PendingMarketFind != null)
                    Ui.Size(Ui.Button(w.Content, "领取淘到的旧物", () => { if (S.ClaimMarketFind()) w.Rebuild(); },
                        17, Ui.ButtonHot), -1, 39);

                var stacks = CollectBag(includeQuestPages: true);
                BagGrid(w.Content, stacks, Mathf.CeilToInt((float)S.CurrentVehicle.CargoCapacity), _bagSel, key =>
                {
                    _bagSel = key;
                    w.Rebuild();
                }, 360);

                BagStack pick = stacks.FirstOrDefault(s => s.Key == _bagSel);
                if (pick != null)
                    Para(w.Content, $"<b>{pick.Name}</b> ×{pick.Count}　占 {Mathf.Max(1, Mathf.CeilToInt((float)(pick.Space - 1e-6)))} 格　{pick.Kg:0.##} 千克\n<color=#655E52>{pick.Kind}</color>", 17);
                else
                    Line(w.Content, stacks.Count == 0 ? "背包是空的 · 去市场 / 农贸 / 网购添置" : "点一格看详情", 17, Ui.Dim);

                if (S.CanOpenFridge) Ui.Size(Ui.Button(w.Content, "打开这里的冰箱", () => OpenFridgeWindow(), 17), -1, 34);
                RectTransform acts = Ui.Row(w.Content, 46);
                if (pick != null && pick.Key.StartsWith("lunch:"))
                    Ui.Size(Ui.Button(acts, (FastFoodCatalog.Packed(pick.Key.Substring(6))?.Drink == true ? "喝一份" : "吃一份") + pick.Name, () =>
                    {
                        S.EatLunchboxNow(pick.Key.Substring(6));
                        w.Rebuild();
                    }, 18), 180);
                if (pick != null && pick.Key.StartsWith("gift:") && GameSession.IsEdibleGift(pick.Key.Substring(5)))
                    Ui.Size(Ui.Button(acts, pick.Key == "gift:" + Gifts.Soda ? "喝一瓶可乐" : "吃一份" + pick.Name, () => { S.ConsumeGift(pick.Key.Substring(5)); w.Rebuild(); }, 17, Ui.ButtonHot), 180);
                else if (pick != null) BuildLifeItemAction(w, acts, pick.Key);

            });
        }
        public void OpenRepairWindow() => OpenRoomWindow("上门维修", 840, 690, BuildRepair, fitContent: true);

        private int _repairDay;

        private void BuildRepair(Window w)
        {
            if (S.HomeVisits.Count > 0)
            {
                foreach (var visit in S.HomeVisits)
                {
                    var item = Ui.Row(w.Content, 64, 10);
                    ItemPortrait(item, "furn:" + visit.TargetId, 56);
                    var details = Ui.Size(Ui.Rect(item, "RepairAppointment"), 0, -1, 1);
                    Ui.VList(details, 3, 0).childAlignment = TextAnchor.MiddleLeft;
                    Line(details, FurnitureLabel(visit.TargetId, 1), 22, Ui.Accent);
                    if (visit.Working)
                        Line(details, $"维修中 · 约剩 {S.RepairWorkMinutesLeft(visit)} 分钟", 17, Ui.Dim);
                    else
                    {
                        var start = new GameTimestamp(visit.StartMinute);
                        Line(details, $"已预约 · {S.DescribeDay(start.Date.TotalDays)} {Ui.Hm(start.MinuteOfDay)} · 已付 {visit.Price}", 17, Ui.Good);
                        Ui.Size(Ui.Button(item, GameText.Translate("取消预约…"), () => ConfirmCancelRepair(w, visit), 17, Ui.ButtonSecondary), 132, 40);
                    }
                }
                if (S.HomeVisits.Any(visit => !visit.Working))
                    Para(w.Content, "请在约定时间留在家里，师傅会来上门维修。", 17, Ui.Dim);
                var actions = Ui.Row(w.Content, 44);
                actions.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
                Ui.Size(Ui.Button(actions, GameText.Translate("知道了"), w.Close, 18, Ui.ButtonHot), 132, 44);
                return;
            }

            var broken = S.BrokenHomeItems().ToList();
            if (broken.Count == 0)
            {
                Line(w.Content, "屋里的东西都是好的。", 18);
                return;
            }
            Para(w.Content, $"至少提前 1 小时预约，上门费预付。18:00 至次日 06:00 加收 50%。请按时在家，维修约 {GameSession.RepairWorkMinutes} 分钟。取消或师傅白跑时，上门费不退。", 17, Ui.Dim);
            foreach (string id in broken)
            {
                string targetId = id;
                FurnitureDef d = FurnitureCatalog.Get(targetId);
                var appliance = Ui.Row(w.Content, 64, 10);
                ItemPortrait(appliance, "furn:" + d.Id, 56);
                Ui.Size(Ui.Label(appliance, $"{d.Name}  →  修好后：{FurnitureCatalog.Get(d.RepairInto).Name}",
                    22, TextAnchor.MiddleLeft, Ui.Accent), 0, -1, 1);
                RectTransform drow = Ui.Row(w.Content, 52);
                for (int off = 0; off < GameSession.RepairBookDays; off++)
                {
                    int o = off;
                    Ui.Size(Ui.Button(drow, S.DescribeDay(S.Clock.Today.TotalDays + o), () =>
                    {
                        _repairDay = o;
                        w.Rebuild();
                    }, 20, Ui.SelectedButton(_repairDay == o)), 124);
                }
                RectTransform hrow = null;
                int col = 0;
                for (int hour = GameSession.RepairFirstHour; hour <= GameSession.RepairLastHour; hour++)
                {
                    if (col == 0) hrow = Ui.Row(w.Content, 56, 8);
                    int hh = hour;
                    long start = (long)(S.Clock.Today.TotalDays + _repairDay) * 1440 + hh * 60;
                    bool ok = S.RepairBookBlocker(targetId, start) == null && S.Ledger.Balance >= S.RepairPrice(d, start);
                    bool night = GameSession.IsRepairNightMinute(hh * 60);
                    Ui.Size(Ui.Button(hrow, $"{hh:00}:00\n<size=17>{S.RepairPrice(d, start)}{(night ? " 夜" : "")}</size>", () =>
                    {
                        S.BookRepair(targetId, start);
                        w.Rebuild();
                    }, 20, interactable: ok), 0, 56, 1);
                    col = (col + 1) % 6;
                }
            }
        }

        private void ConfirmCancelRepair(Window owner, HomeVisit visit)
        {
            var session = S;
            OpenWindow("取消上门维修", 560, 300, confirm =>
            {
                Para(confirm.Content, $"取消后，已支付的上门费 {visit.Price} 不退。", 18);
                var actions = Ui.Row(confirm.Content, 44, 8);
                Ui.Size(Ui.Button(actions, "保留预约", confirm.Close, 18, Ui.ButtonSecondary), 0, 44, 1);
                Ui.Size(Ui.Button(actions, "确认取消", () =>
                {
                    if (S == session && session.VisitFor(visit.TargetId) == visit) session.CancelRepair(visit.TargetId);
                    confirm.Close();
                    owner.Rebuild();
                }, 18, Ui.ButtonDanger), 0, 44, 1);
            }, fitContent: true);
        }

        // ---------- 日程 ----------

        public void OpenSchedulePanel() => OpenCalendar();
        private void BuildPersonalSchedule(Window w)
        {
            w.LiveConversation = false;
            int today = S.Clock.Today.TotalDays;
            var entries = S.Schedule().ToLookup(e =>
            {
                int startDay = (int)(e.Minute / GameTimestamp.MinutesPerDay);
                return e.Kind == GameSession.BarStockInviteKind ? Math.Max(today, startDay) : startDay;
            });
            Line(w.Content, GameText.Format("笔记本 · 接下来 {0} 天", NotebookDays), 17, Ui.Accent);
            for (int day = today; day < today + NotebookDays; day++)
            {
                var card = BrandCard(w.Content, "");
                Line(card, DateLabel(day), 18, Ui.Accent);
                if (!entries.Contains(day)) Line(card, GameText.Translate("暂无安排"), 16, Ui.Dim);
                foreach (var e in entries[day])
                {
                    if (FriendScheduleRow(card, e)) continue;
                    RectTransform row = Ui.Row(card, 44);
                    string color = "#" + ColorUtility.ToHtmlStringRGB(e.Kind == "appointment" ? Ui.Accent
                        : e.Kind is "repair" or "repairing" ? Ui.Good : Ui.TextColor);
                    Ui.Size(Ui.Label(row, CalendarTimeText(e), 18, TextAnchor.MiddleLeft, Ui.Dim), e.TimeTemplate != null ? 174 : 80);
                    Ui.Size(ProductText(row, $"<color={color}>{GameText.Render(e.Text, e.TextTemplate)}</color>", 17), -1, -1, 1);
                    if (e.ActivityId != null)
                    {
                        string id = e.ActivityId;
                        Ui.Size(Ui.Button(row, "查看日程", () => OpenCityActivityDetail(id), 16), 90);
                        ScheduleActivityGoButton(row, id);
                    }
                    if (e.VenueSponsorId != null)
                        Ui.Size(Ui.Button(row, "查看活动", () => OpenVenueSponsorReport(e.VenueSponsorId), 16), 94, 40);
                    if (e.ExpoId != null)
                    {
                        string expoId = e.ExpoId;
                        Ui.Size(Ui.Button(row, "参展安排", () => OpenBookedExpo(expoId), 16), 94, 40);
                    }
                    if (e.Kind == "wallet_return" && S.WalletReturnStation is Place station)
                        Ui.Size(Ui.Button(row, S.CurrentPlace == station ? "查看站内交接" : "前往地铁站",
                            OpenWalletReturnDestination, 16), 114, 40);
                    if (e.Kind == "repair")
                    {
                        var visit = S.HomeVisits.FirstOrDefault(v => v.StartMinute == e.Minute && !v.Working);
                        if (visit != null)
                            Ui.Size(Ui.Button(row, GameText.Translate("取消预约…"), () => ConfirmCancelRepair(w, visit), 16, Ui.ButtonSecondary), 118, 40);
                    }
                }
                if (day == today) BuildScheduledEventFollowUps(w);
            }
        }

        private void ScheduleActivityGoButton(Transform row, string activityId)
        {
            var activity=S.CityActivities.FirstOrDefault(a=>a.Id==activityId && a.Active);
            bool here=activity!=null && S.CurrentPlace?.Id==activity.VenueId;
            string blocker=_ctrl.Placing?"请先结束摆放家具。":CityActivityMenuOrTravelBlocker(activityId);
            string early = activity != null && !here && blocker == null ? S.CityActivityEarlyDepartureHint(activity) : null;
            bool walk = S.CityActivityService(activity)?.Id == "hike";
            string action = !here ? "一键前往" : walk ? activity.State == CityActivityPhase.Running ? "散步详情" : "选择路线" : "打开菜单";
            Ui.Size(Ui.Button(row,action,()=>GoToScheduledCityActivity(activityId),16,
                early == null ? Ui.ButtonHot : Ui.ButtonSecondary,blocker==null),94,40)
                .Tip(blocker ?? early ?? (here ? walk ? "查看散步详情或选择步道。" : "已到达约定场所，打开菜单或服务。"
                    : "沿实际路线前往约定场所；按 WASD 可随时接管。"));
        }

        // ---------- 笔记本（没智能手机时的日程）----------

        /// <summary>笔记本只记最近几天（含今天）；日历 app 能看到以后所有的。</summary>
        private const int NotebookDays = 5;

        /// <summary>“1月2日 周二（今天）”。</summary>
        private string DateLabel(int totalDays)
        {
            var date = new PCShopSell.Core.Time.GameDate(totalDays);
            int delta = totalDays - S.Clock.Today.TotalDays;
            string rel = delta == 0 ? "（今天）" : delta == 1 ? "（明天）" : delta == 2 ? "（后天）" : "";
            return GameText.Format("{0}{1}日 {2}{3}", CalendarMonth(date.Month), date.Day,
                CalendarWeekday(date.Weekday, false), GameText.Translate(rel));
        }

        private static string CalendarMonth(int month)
        {
            var culture = MenuLocalization.FormatCulture(MenuLocalization.Current);
            return MenuLocalization.Current == GameLanguage.Chinese
                ? month + "月"
                : culture.DateTimeFormat.GetMonthName(month);
        }

        private static string CalendarWeekday(GameWeekday day, bool shortName)
        {
            if (!shortName) return GameText.Translate(Ui.WeekdayName(day));
            if (MenuLocalization.Current == GameLanguage.Chinese) return "一二三四五六日"[(int)day].ToString();
            var culture = MenuLocalization.FormatCulture(MenuLocalization.Current);
            return culture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)(((int)day + 1) % 7));
        }

        private static readonly Color Paper = new Color(0.95f, 0.91f, 0.80f);
        private static readonly Color Ink = new Color(0.16f, 0.20f, 0.40f);
        private static readonly Color InkRed = new Color(0.62f, 0.20f, 0.16f);
        private static readonly Color PaperLine = new Color(0.55f, 0.65f, 0.80f, 0.55f);

        /// <summary>笔记本：约好的事自动记在本子上，纸张、横线、红边线、螺旋圈，没有提醒。</summary>
        public void OpenNotebook() => OpenSchedulePanel();



        private static void RuledLine(Transform parent)
        {
            Image line = Ui.Panel(parent, "Rule", PaperLine);
            line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            line.rectTransform.Anchor(0, 0, 1, 0, 0, 0, 0, -1);
        }

        public void OpenCookerWindow()
        {
            if (OpeningMealPreludePending) { RemindOpeningMeal(); return; }
            if (S.OpeningMealTutorialPending && S.OpeningMealStep == 0)
            {
                if (S.StreetOpening && !S.CookRice(.5, null)) return;
                _cookKg = OpeningMealRiceKg;
            }
            _cookFishPickerOpen = false;
            bool breakfast = S.StreetOpening && S.OpeningMealTutorialPending;
            OpenRoomWindow("电饭锅", breakfast ? 630 : CookerWindowWidth, breakfast ? 338 : 560,
                BuildCooker, allowDuringOpeningMeal: true, scrollContent: false, fitContent: breakfast);
        }

        private int _wakeMinute = 8 * 60;
        private void BuildBed(Window w, bool showHelp, Action toggleHelp, Action<Func<bool>> confirmSleep)
        {
            PlayerStats stats = S.Player;
            var status = Ui.Row(w.Content, 28, 12);
            Ui.Size(Ui.Label(status, GameText.Format("精力 <b>{0:0}/{1:0}</b>", stats.Energy, stats.MaxEnergy), 17), 130);
            Ui.Size(Ui.Label(status, GameText.Format("近 24 小时已睡 <b>{0:0.#}/8 小时</b>", S.SleepHoursLast24), 17), 225);
            Ui.Size(Ui.Label(status, GameText.Format("欠觉 <b>{0:0.##} 小时</b>", stats.SleepDebt), 17,
                color: stats.SleepDebt > 0 ? Ui.Accent : Ui.TextColor), -1, -1, 1).name = "SleepDebt";
            if (S.EnergyExhausted) Line(w.Content, LocalizedExhaustion(), 17, Ui.Warn);
            bool primaryHome = S.CurrentPlace == S.Home;
            if (primaryHome && !S.HomeHas(FurnitureRole.Bed))
                Line(w.Content, GameText.Translate("屋里没有床，睡地铺恢复较慢。"), 16, Ui.Warn);

            int now = S.Clock.MinuteOfDay;
            const int dayMinutes = GameTimestamp.MinutesPerDay;
            string WakeLabel(int duration)
            {
                int wake = now + duration;
                return GameText.Format(wake < dayMinutes ? "今天 {0} 起床" : "明天 {0} 起床", Ui.Hm(wake % dayMinutes));
            }

            var presets = Ui.Row(w.Content, 74, 8);
            var tomorrow = S.OpeningTomorrow;
            int opening = tomorrow?.Sim.OpenMinute ?? -1;
            int commute = tomorrow != null ? S.CityTravelMinutes(tomorrow.Place) : 0;
            // Leave time to get from the bedroom to the door, walk inside the store and unload.
            int leaveAt = opening - commute - 50;
            bool suggest = leaveAt >= 0 && leaveAt < now;
            if (suggest)
                SleepPreset(presets, "结束今天", "明早 " + Ui.Hm(leaveAt) + " 起床",
                    () => confirmSleep(() => S.RestBeforeOpening(leaveAt)), Ui.ButtonHot, S.IsSleepTime);
            SleepPreset(presets, GameText.Translate("睡 8 小时"), WakeLabel(8 * 60), () => confirmSleep(() => S.SleepEightHours()),
                suggest ? Ui.ButtonBg : Ui.ButtonHot, S.IsSleepTime);
            SleepPreset(presets, GameText.Translate("小睡 2 小时"), WakeLabel(2 * 60), () => confirmSleep(() => S.Nap()),
                Ui.ButtonBg, true);

            var rule = Ui.Panel(w.Content, "SleepSectionRule", Ui.Edge);
            rule.raycastTarget = false;
            Ui.Size(rule, -1, 1);
            Line(w.Content, GameText.Translate(suggest ? "结束今天会照常结算生活开销，也可自选起床时间" : "自选起床时间"), suggest ? 16 : 20);
            _wakeMinute = QuarterHourClock(_wakeMinute);
            int duration = (_wakeMinute - now + dayMinutes) % dayMinutes;
            var picker = ClockSelector(w.Content, "起床", _wakeMinute,
                value => { _wakeMinute = value; w.RequestRebuild(); }, showLabel: false);
            Ui.Size(Ui.Button(picker, GameText.Translate("睡到这个时间"), () => confirmSleep(() => S.SleepUntil(_wakeMinute)),
                19, Ui.ButtonHot, S.IsSleepTime && duration > 0), 150, 42);
            string preview = duration > 0 ? GameText.Format("{0} · 睡 {1}", WakeLabel(duration), SleepDurationText(duration))
                : GameText.Translate("请选择与当前不同的起床时间");
            Line(w.Content, preview, 17, Ui.Dim).name = "SleepWakePreview";

            var help = Ui.Button(w.Content, (showHelp ? "▾ " : "▸ ") + GameText.Translate("睡眠说明"), toggleHelp, 16, Ui.PanelBg);
            help.name = "SleepGuideToggle";
            help.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            Ui.Size(help, -1, 28);
            if (showHelp)
            {
                Para(w.Content, GameText.Translate("小睡也计入近 24 小时的睡眠。精力耗尽后连续清醒 4 小时会疲劳晕倒，睡觉可结束倒计时。"), 16, Ui.Dim);
                Para(w.Content, GameText.Format(primaryHome ? "{0} · {1}。床、窗帘和室温会影响休息效果。"
                    : "{0} · {1}。这套住宅使用房间里配好的床。", LocalizedWeatherSummary(), LocalizedComfortSummary()), 16, Ui.Dim);
            }
        }

        private string LocalizedExhaustion() => GameText.Format("精力耗尽｜剩余清醒时间：{0}小时{1}分钟",
            S.EnergyAwakeMinutesLeft / 60, S.EnergyAwakeMinutesLeft % 60);

        private static string SleepDurationText(long duration)
        {
            string hours = duration >= 60 ? GameText.Format("{0} 小时", duration / 60) : "";
            string minutes = duration % 60 > 0 ? GameText.Format("{0} 分钟", duration % 60) : "";
            return (hours + " " + minutes).Trim();
        }

        private static void SleepPreset(Transform parent, string title, string wake, Action sleep, Color color, bool enabled)
        {
            var button = Ui.Button(parent, title, sleep, 22, color, enabled);
            Ui.Size(button, -1, 74, 1);
            var label = button.GetComponentInChildren<Text>();
            label.fontStyle = FontStyle.Bold;
            label.rectTransform.Anchor(0, 1, 1, 1, 8, -38, 8, 7);
            Ui.Label(button.transform, wake, 16, TextAnchor.MiddleCenter, color == Ui.ButtonHot ? Ui.TextColor : Ui.Dim)
                .rectTransform.Anchor(0, 0, 1, 1, 8, 7, 8, 38);
        }

        private double _cookKg = 0.5;
        private string _cookIngredient;
        private string _cookFish;
        private bool _cookFishPickerOpen;
        private const float CookerWindowWidth = 760;
        private const float CookFishPickerSideWidth = 362;
        private const float CookFishPickerGap = 14;
        private static readonly Color CookFishFill = new Color32(190, 216, 202, 255);
        private static readonly Color CookFishInk = new Color32(39, 76, 62, 255);

        private static bool CookFishPickerFitsBeside(Window w) =>
            w.Root.rect.width >= CookerWindowWidth + 2 * (CookFishPickerSideWidth + CookFishPickerGap + 16);

        private void BuildCooker(Window w)
        {
            if (w.TitleText != null) w.TitleText.text = GameText.Translate("电饭锅");
            S.RefreshCooking();
            Pantry pantry = S.Pantry;
            CookJob job = pantry.Cooking;
            bool canConfigure = !pantry.PotBusy;
            bool holdClock = job == null;
            if (w.Holds != holdClock)
            {
                if (holdClock) S.Time.Hold();
                else if (S.Time.IsHeld) S.Time.Release();
                w.Holds = holdClock;
            }

            if (S.StreetOpening && S.OpeningMealTutorialPending && S.OpeningMealStep >= 1)
            {
                BuildStreetBreakfast(w);
                return;
            }
            double rice = S.HomeCookingRiceKg;
            var fishOptions = canConfigure ? FishingCatalog.Fish
                .Select(fish => (fish, count: S.HomeCookingIngredientCount(fish.Id)))
                .Where(option => option.count > 0).ToArray() : Array.Empty<(FishDefinition fish, int count)>();
            if (canConfigure)
            {
                _cookKg = rice < Pantry.MinCookRiceKg ? rice : Math.Clamp(_cookKg, Pantry.MinCookRiceKg, rice);
                _cookIngredient = Ingredients.GetRiceCookerRecipe(_cookIngredient)?.Id;
                if (!fishOptions.Any(option => option.fish.Id == _cookFish)) _cookFish = null;
            }
            bool showFishPicker = canConfigure && _cookFishPickerOpen && fishOptions.Length > 0;
            bool sideBySide = showFishPicker && CookFishPickerFitsBeside(w);
            bool controlsEnabled = canConfigure && (!showFishPicker || sideBySide);

            int cookedBowls = pantry.CookedBowls;
            FoodBatch batch = job?.Batch ?? pantry.Cooked.FirstOrDefault(food => food.Count > 0);
            string mealId = canConfigure ? Pantry.MealId(_cookIngredient, _cookFish) : batch?.Id ?? "rice";
            int fishSeparator = mealId.IndexOf('+');
            var ingredient = Ingredients.GetRiceCookerRecipe(fishSeparator < 0 ? mealId : mealId.Substring(0, fishSeparator));
            var addedFish = fishSeparator < 0 ? null : FishingCatalog.Get(mealId.Substring(fishSeparator + 1));
            double chosenKg = job != null ? (double)job.Batch.Count / Pantry.BowlsPerKg : _cookKg;
            int need = Pantry.IngredientUnitsForRice(chosenKg);
            int available = canConfigure && ingredient != null ? S.HomeCookingIngredientCount(ingredient.Id) : 0;
            bool enoughIngredient = ingredient == null || available >= need;
            bool enoughRice = rice >= Pantry.MinCookRiceKg;

            string Stats() => GameText.Format("饱腹 {0:0}  健康 {1:0}   可用大米：{2:0.##} 千克   背包里的饭盒：{3} 盒",
                S.Player.Hunger, S.Player.Health, S.HomeCookingRiceKg, S.Backpack.Lunchboxes);
            var stats = Line(w.Content, Stats(), 17);
            Line(w.Content, GameText.Translate("米量"), 17);
            var riceRow = Ui.Row(w.Content, 44);
            riceRow.name = "OpeningMealRice";
            foreach (double amount in new[] { 0.25, 0.5, 1, 1.5, 2.5 })
            {
                bool selected = cookedBowls == 0 && Math.Abs(chosenKg - amount) < 1e-6;
                Ui.Size(Ui.Button(riceRow, GameText.Format("{0} 千克", amount), () =>
                {
                    _cookKg = amount;
                    if (S.OpeningMealTutorialPending) _openingMealCookStage = 1;
                    w.Rebuild();
                }, 17, Ui.SelectedButton(selected), controlsEnabled && rice >= amount), 90);
            }

            Line(w.Content, GameText.Translate("做法"), 17);
            var recipeRow = Ui.Row(w.Content, 44);
            recipeRow.name = "OpeningMealRecipe";
            void RecipeOption(IngredientDef recipe)
            {
                string id = recipe?.Id;
                bool enough = recipe == null || canConfigure && S.HomeCookingIngredientCount(id) >= need;
                Ui.Size(Ui.Button(recipeRow, GameText.Translate(recipe?.DishName ?? "白饭"), () =>
                {
                    _cookIngredient = id;
                    if (S.OpeningMealTutorialPending) _openingMealCookStage = 2;
                    w.Rebuild();
                }, 17, Ui.SelectedButton(ingredient?.Id == id), controlsEnabled && enough), 0, 44, 1);
            }

            RecipeOption(null);
            foreach (IngredientDef recipe in Ingredients.RiceCookerRecipes) RecipeOption(recipe);

            var fishRow = Ui.Row(w.Content, 40, 8);
            if (addedFish != null) ItemPortrait(fishRow, "ing:" + addedFish.Id, 34);
            string fishLabel = addedFish != null ? GameText.Format("本锅用 {0} 1 条", GameText.Translate(addedFish.Name))
                : GameText.Translate(canConfigure && fishOptions.Length == 0 ? "暂无鱼可加" : "未加鱼");
            Ui.Size(Ui.Label(fishRow, fishLabel, 16, color: addedFish == null ? Ui.Dim : CookFishInk), 0, 40, 1);
            bool canAddFish = controlsEnabled && fishOptions.Length > 0;
            var fishButton = Ui.Size(Ui.Button(fishRow, GameText.Translate(showFishPicker ? "收起选鱼" : "加鱼"), () =>
            {
                _cookFishPickerOpen = !showFishPicker;
                w.Rebuild();
            }, 16, canAddFish ? CookFishFill : Ui.ButtonBg, canAddFish), 104, 36);
            fishButton.name = "CookFishPickerToggle";
            if (canAddFish)
            {
                Ui.UseCaptionInk(fishButton, CookFishInk);
                fishButton.GetComponentInChildren<Text>().fontStyle = FontStyle.Bold;
                Ui.FlatBorder(fishButton.image, Color.Lerp(CookFishFill, CookFishInk, showFishPicker ? .75f : .48f));
            }

            int bowls = cookedBowls > 0 ? cookedBowls : batch?.Count ?? Mathf.RoundToInt((float)(chosenKg * Pantry.BowlsPerKg));
            var preview = Ui.Size(Ui.Panel(w.Content, "CookerMealPreview", Ui.PanelBg2), -1, 124);
            var details = Ui.Rect(preview.transform, "CookerMealDetails").Anchor(0, 0, 1, 1, 10, 6, 166, 6);
            Ui.VList(details, 3, 0).childAlignment = TextAnchor.MiddleLeft;
            string name = GameText.Translate(GameSession.MealName(fishSeparator < 0 ? mealId : mealId.Substring(0, fishSeparator)));
            if (addedFish != null) name += " + " + GameText.Translate(addedFish.Name);
            Line(details, GameText.Format(cookedBowls > 0 ? "{0} · 剩 {1} 碗" : "{0} · 约 {1} 碗", name, bowls), 19, Ui.Accent).fontStyle = FontStyle.Bold;
            double hunger = batch?.Hunger ?? Pantry.BaseBowlHunger + (ingredient?.HungerBonus ?? 0) + (addedFish?.MealHungerBonus ?? 0);
            double health = batch?.Health ?? (ingredient?.HealthBonus ?? 0) + (addedFish?.MealHealthBonus ?? 0);
            string effects = GameText.Format("营养 {0:+0.#;-0.#;0} · 心情 {1:+0.#;-0.#;0}", GameSession.MealNutrition(mealId),
                GameSession.MealMood(mealId));
            Ui.Label(details, GameText.Format("每碗 · 饱腹 +{0:0.#}", hunger)
                + (health > 0 ? GameText.Format(" · 健康 +{0:0.##}", health) : "") + " · " + effects, 16);
            if (cookedBowls == 0 && S.HomeCookingFishWorkEffect(addedFish?.Id, GameText.Translate) is string workEffect)
                Ui.Label(details, GameText.Format("首次吃这锅 · {0}", workEffect), 16, color: Ui.Good);
            if (cookedBowls > 0)
                Ui.Label(details, GameText.Format("保质期 · {0}", FoodExpiryBadge.Countdown(batch.ExpireDay, S.Clock.Now.TotalMinutes)), 15, color: Ui.Dim);
            else if (canConfigure && !enoughRice)
                Ui.Label(details, GameText.Translate("可用大米不足 0.25 千克。"), 16, color: Ui.Warn);
            else if (canConfigure && ingredient != null)
                Ui.Label(details, GameText.Format("本锅用 {0} {1:0.##} 千克 · 库存 {2:0.##} 千克", GameText.Translate(ingredient.Name),
                    need * ingredient.WeightKg, available * ingredient.WeightKg),
                    15, color: enoughIngredient ? Ui.Dim : Ui.Warn);

            var display = BuildCookerDisplay(preview.transform);
            var actions = Ui.Row(w.Content, 48, 6);
            if (job != null)
            {
                int readyMinuteOfDay = (int)(job.ReadyMinute % GameTimestamp.MinutesPerDay);
                actions.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var progress = ActivityProgress.Create(actions, ActivityProgressKind.Cooking);
                Ui.Size(Ui.Label(actions, GameText.Format("焖饭中 · 预计 {0} 煮好", Ui.Hm(readyMinuteOfDay)), 18), 0, 48, 1);
                long shownMinute = -1;
                w.RefreshContent = () =>
                {
                    if (pantry.Cooking != job)
                    {
                        w.RequestRebuild();
                        return;
                    }
                    long remaining = pantry.CookMinutesLeft(S.Clock.Now.TotalMinutes);
                    if (remaining == shownMinute) return;
                    shownMinute = remaining;
                    progress.SetProgress(1f - remaining / (float)Pantry.CookMinutes);
                    stats.text = Stats();
                    display.text = GameText.Format("<size=26><b>{0}</b></size> 分钟", remaining);
                };
                w.RefreshContent();
            }
            else if (cookedBowls > 0)
            {
                display.text = GameText.Translate("饭好了");
                BuildCookerTakeActions(w, actions, pantry);
            }
            else
            {
                display.text = GameText.Translate("待机");
                var start = Ui.Button(actions, GameText.Format("开始焖饭 · {0} 分钟", Pantry.CookMinutes), () =>
                {
                    if (S.CookRice(_cookKg, _cookIngredient, _cookFish))
                    {
                        _cookFish = null;
                        _cookFishPickerOpen = false;
                    }
                    w.Rebuild();
                }, 19, Ui.ButtonHot, controlsEnabled && enoughRice && enoughIngredient);
                Ui.Size(start, 0, 48, 1).name = "OpeningMealStart";
            }

            if (showFishPicker)
            {
                BuildCookFishPicker(w, fishOptions, addedFish, sideBySide);
                w.RefreshContent = () =>
                {
                    if (pantry.PotBusy || sideBySide != CookFishPickerFitsBeside(w)) w.RequestRebuild();
                };
            }
            BindOpeningMealCooker(w);
        }

        private static Text BuildCookerDisplay(Transform preview)
        {
            var cooker = Ui.Rect(preview, "CookerIllustration").Anchor(1, .5f, 1, .5f, -152, -51, 12, -51);
            Part("Handle", Ui.ChromeEdge, 39, 79, 62, 23, .55f);
            Part("HandleOpening", Ui.PanelBg2, 44, 77, 52, 20, .55f);
            Part("Body", new Color32(228, 213, 179, 255), 0, 0, 140, 76, .56f);
            Part("Lid", new Color32(233, 221, 191, 255), 0, 71, 140, 16, .7f);
            Part("LidSeam", new Color32(151, 136, 107, 255), 2, 70, 136, 2);
            Part("Switch", new Color32(136, 128, 106, 255), 57, 8, 26, 6);
            var screen = Part("Display", Ui.Chrome, 11, 20, 118, 40);
            var label = Ui.Label(screen, "", 14, TextAnchor.MiddleCenter, Ui.ChromeGold);
            label.name = "CookerCountdown";
            label.rectTransform.Fill();
            return label;

            RectTransform Part(string name, Color color, float x, float y, float width, float height, float cornerScale = 1)
            {
                var image = Ui.Panel(cooker, name, color);
                Ui.Round(image);
                image.pixelsPerUnitMultiplier = cornerScale;
                image.raycastTarget = false;
                return image.rectTransform.Anchor(0, 0, 0, 0, x, y, -(x + width), -(y + height));
            }
        }

        private void BuildCookerTakeActions(Window w, Transform actions, Pantry pantry)
        {
            actions.name = "OpeningMealTake";
            Ui.Size(Ui.Button(actions, GameText.Translate("现在吃一碗"), () => TakeFood(S.EatBowlAtHome), 18, Ui.ButtonHot),
                0, 48, 1).name = "OpeningMealEat";
            Ui.Size(Ui.Button(actions, GameText.Translate("装 1 盒进背包"), () => TakeFood(() => S.PackLunch(1)), 17), 0, 48, 1);
            Ui.Size(Ui.Button(actions, GameText.Translate("全部装进背包"), () => TakeFood(() => S.PackLunch(pantry.CookedBowls)), 17),
                0, 48, 1).name = "OpeningMealPackAll";

            if (S.CanOpenFridge && !S.OpeningMealTutorialPending)
                Ui.Size(Ui.Button(actions, GameText.Translate("存入冰箱"), () =>
                {
                    S.ChillCookedFood(pantry.CookedBowls);
                    w.Rebuild();
                }, 17), 0, 48, 1);

            void TakeFood(Func<bool> take)
            {
                bool tutorial = S.OpeningMealTutorialPending;
                if (!take()) return;
                if (!tutorial || S.OpeningMealTutorialPending)
                {
                    w.Rebuild();
                    return;
                }

                // 饭盒说明关掉后，再展示「做第一顿饭」的奖励。
                w.Close();
                if (S.Backpack.Lunchboxes > 0)
                    OpenPopup("饭盒带好了", $"背包里的饭盒会在饭点或饿了时{Ui.Emphasize("自动吃")}。\n放进{Ui.Emphasize("冰箱")}可{Ui.Emphasize("暂停保质期倒计时")}。",
                        null, onClosed: RefreshOpeningTutorialHandoff);
                else
                    RefreshOpeningTutorialHandoff();
            }
        }

        private void BuildCookFishPicker(Window w, (FishDefinition fish, int count)[] options,
            FishDefinition selected, bool sideBySide)
        {
            const int padding = 8, gap = 6, cellSize = 80;
            int columns = sideBySide ? 4 : 8;
            int slots = Mathf.Max(16, options.Length);
            int rows = (slots + columns - 1) / columns;
            float height = padding * 2 + (rows + 2) * gap + rows * cellSize + 32 + 27 + 36;

            RectTransform parent = w.Content;
            if (!sideBySide)
            {
                var scrim = Ui.Panel(parent, "FishPickerBackdrop", Ui.WorldShade);
                scrim.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                parent = scrim.rectTransform.Fill();
            }
            var panel = Ui.FlatPanel(parent, "CookFishInventory", Ui.PanelBg, Ui.FlatWellEdge).rectTransform;
            panel.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            if (sideBySide)
                panel.Anchor(1, 1, 1, 1, CookFishPickerGap, 38 - height, -(CookFishPickerGap + CookFishPickerSideWidth), -38);
            else
                panel.Anchor(0, .5f, 1, .5f, 22, -height * .5f, 22, -height * .5f);

            Ui.VList(panel, gap, padding);
            var header = Ui.Row(panel, 32);
            Ui.Size(Ui.Label(header, "选鱼", 19), 0, 32, 1);
            Ui.Size(Ui.Button(header, "关闭", () => { _cookFishPickerOpen = false; w.Rebuild(); }, 15, Ui.ButtonSecondary), 64, 32);
            Line(panel, "背包和家中后仓 · 每锅用 1 条", 15, Ui.Dim);

            for (int first = 0; first < slots; first += columns)
            {
                var row = Ui.Row(panel, cellSize, gap);
                for (int i = first; i < first + columns; i++)
                {
                    if (i >= options.Length)
                    {
                        var empty = Ui.Size(Ui.FlatPanel(row, "Empty", Ui.FlatBand, Ui.FlatWellEdge), cellSize, cellSize);
                        empty.raycastTarget = false;
                        continue;
                    }
                    var (fish, count) = options[i];
                    bool active = selected == fish;
                    var slot = Ui.Size(Ui.Button(row, fish.Name, () => { _cookFish = fish.Id; w.Rebuild(); }, 14,
                        Ui.SelectedButton(active)), cellSize, cellSize);
                    slot.name = "CookFishSlot_" + fish.Id;
                    Ui.FlatBorder(slot.image, active ? Ui.Accent : Ui.FlatWellEdge, active ? 2 : 1);
                    var label = slot.GetComponentInChildren<Text>();
                    label.rectTransform.Anchor(0, 0, 1, .25f, 2, 2, 2, 0);
                    FillItemPortrait(slot.transform, "ing:" + fish.Id).Anchor(.17f, .25f, .83f, .98f);
                    var badge = Ui.FlatPanel(slot.transform, "BagQuantity", Ui.PanelBg, Ui.FlatWellEdge);
                    badge.raycastTarget = false;
                    badge.rectTransform.Anchor(1, 1, 1, 1, -42, -21, 2, 2);
                    Ui.Label(badge.transform, $"×{count}", 13, TextAnchor.MiddleCenter, Ui.Accent).rectTransform.Fill(1);
                    slot.Tip(S.HomeCookingFishWorkEffect(fish.Id) is string bonus ? $"{fish.Name} · 首次吃这锅 {bonus}" : fish.Name);
                }
            }

            var footer = Ui.Row(panel, 36);
            string picked = selected == null ? "未选鱼" : selected.Name;
            Ui.Size(Ui.Label(footer, picked, 16, color: Ui.Dim), 0, 36, 1);
            Ui.Size(Ui.Button(footer, "不加鱼", () => { _cookFish = null; w.Rebuild(); }, 15,
                interactable: selected != null), 84, 36);
        }

        // ---------- “我的” ----------

        private string WorkbenchAccessReason
        {
            get
            {
                if (S.CanUseHomeWorkbench) return null;
                if (!S.DebugHomeWorkbenchEnabled && !S.HomeWorkbenchInstalled)
                {
                    if (!S.OwnsHomeWorkbench) return S.HomeWorkbenchInTransit ? "居家办公台正在送货" : "到新桥数码购买居家办公台";
                    if (!S.CanDecorateCurrentResidence) return "到收货的住处安装";
                    if (S.FurnitureToPlace(false, GameSession.HomeWorkbenchId) == 0)
                        return "工作台不在当前住处，请到收货地址，或先把它存入这里的后仓。";
                    return S.FurnitureEditBlocker(false) ?? "点击开始摆放居家办公台";
                }
                return !S.CanDecorateCurrentResidence ? "回家后可用" : S.IsWorking ? "下班后可用" : "结束当前活动或行程后可用";
            }
        }
        private enum MyPage { Profile, Food, Residence, Contacts, Relations, Assets }
        private MyPage _myPage;
        private Window _myWindow;
        private bool _myLeaseExpanded;
        private AvatarPreview _myPortrait;
        private string _myPortraitOutfit;

        public void OpenMyPanel() => OpenMyPanel(_myPage);

        private void OpenMyPanel(MyPage page)
        {
            bool changed = _myPage != page;
            _myPage = page;
            if (_myWindow != null && !_myWindow.Closed)
            {
                _myWindow.Root.SetAsLastSibling();
                _myWindow.ResetScrollOnRebuild |= changed;
                _myWindow.Rebuild();
                return;
            }
            if (OpeningMealRestricted) { RemindOpeningMeal(); return; }
            _myWindow = OpenWindow("我的", 1640, 940, BuildMyPanel, scrollContent: false, onClosed: () =>
            {
                _myWindow = null;
                _myPortrait?.Destroy();
                _myPortrait = null;
                _myPortraitOutfit = null;
            });
            _myWindow.Root.name = "Workspace_personal";
        }

        private void BuildMyPanel(Window w)
        {
            var nav = Ui.Row(w.Content, 40, 8);
            string[] names = { "个人资料", "饮食", "住处", "我的资产", "通讯录", "人际关系图" };
            var pages = new[] { MyPage.Profile, MyPage.Food, MyPage.Residence, MyPage.Assets, MyPage.Contacts, MyPage.Relations };
            for (int i = 0; i < names.Length; i++)
            {
                MyPage tab = pages[i];
                var button = Ui.Size(Ui.Button(nav, GameText.Translate(names[i]), () =>
                {
                    if (_myPage != tab) OpenMyPanel(tab);
                }, 19, Ui.TabFill(_myPage == tab)), 0, 40, 1);
                Ui.StyleTab(button);
                Ui.ButtonArtwork(button, tab switch
                {
                    MyPage.Profile => UiIcon.Profile, MyPage.Food => UiIcon.Hunger, MyPage.Residence => UiIcon.Home,
                    MyPage.Assets => UiIcon.Ledger, MyPage.Contacts => UiIcon.Contacts, _ => UiIcon.Relations
                }, size: 32);
                button.name = "MyTab_" + (int)tab;
            }

            if (_myPage == MyPage.Contacts)
            {
                BuildContactsContent(w, closeOnDriverCall: false);
                return;
            }
            if (_myPage == MyPage.Relations)
            {
                BuildRelationsContent(w, personal: true);
                return;
            }

            if (_myPage == MyPage.Assets)
            {
                var assets = PhoneFlexibleScroll(w.Content, "MyAssetsContent");
                var parent = w.Content;
                w.Content = assets;
                try { BuildMyAssets(w); }
                finally { w.Content = parent; }
                return;
            }
            var body = PhoneFlexibleScroll(w.Content, "MyPageContent");
            body.parent.parent.GetComponent<Image>().color = Color.clear;
            switch (_myPage)
            {
                case MyPage.Food: BuildMyFood(w, body); break;
                case MyPage.Residence: BuildMyResidence(w, body); break;
                default: BuildMyProfile(w, body); break;
            }
        }

        private Texture MyPortraitTexture()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            _myPortrait ??= new AvatarPreview(portrait: true);
            string outfit = S.Outfit.Id;
            string portraitKey = outfit + "|" + S.Identity.Hair + "|" + S.Identity.Face + "|" + S.Identity.Brows + "|" + S.Identity.Eyes + "|" + S.Identity.Skin + "|" + S.Identity.HairRgb;
            if (_myPortraitOutfit != portraitKey)
            {
                _myPortrait.Render(outfit);
                _myPortraitOutfit = portraitKey;
            }
            return _myPortrait.Texture;
        }

        private static RectTransform MyCard(Transform parent, string name, float width, float height, float flex = 0)
        {
            var card = Ui.FlatPanel(parent, name, Ui.ButtonBg).rectTransform;
            Ui.Size(card, width, height, flex);
            Ui.VList(card, 7, 12);
            return card;
        }

        private static void MyFact(Transform parent, string title, string value, UiIcon icon = UiIcon.None)
        {
            var fact = MyCard(parent, title, 0, 70, 1);
            var layout = fact.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 8, 6);
            layout.spacing = 0;
            var heading = Ui.Row(fact, 23, 6);
            var art = Ui.Artwork(heading, icon);
            if (art != null) Ui.Size(art, 24, 22);
            Ui.Size(Ui.Label(heading, GameText.Translate(title), 15, color: Ui.Dim), 0, 23, 1);
            Ui.Size(Ui.Label(fact, "<b>" + value + "</b>", 20), -1, 32);
        }

        private void BuildMyProfile(Window w, Transform body)
        {
            var stats = S.Player;
            var top = Ui.Row(body, 320, 14);

            var identity = MyCard(top, "MyIdentity", 550, 320);
            var intro = Ui.Row(identity, 292, 22);
            var portrait = Ui.Size(Ui.Panel(intro, "MyPortraitFrame", Ui.Chrome), 198, 280).rectTransform;
            var face = Ui.Rect(portrait, "MyPortrait").Fill(2).gameObject.AddComponent<RawImage>();
            face.texture = MyPortraitTexture();
            face.raycastTarget = false;
            if (face.texture == null) face.color = Ui.PanelBg;
            var info = Ui.Rect(intro, "MyIdentityText");
            Ui.Size(info, 0, 280, 1);
            var layout = Ui.VList(info, 8, 5);
            layout.childAlignment = TextAnchor.MiddleLeft;
            Line(info, S.Identity.Name, 32);
            double fame = S.HasShop ? S.PlayerShop.Reputation : 0;
            Line(info, GameText.Format("名望 {0:0.#} · {1}", fame, GameText.Translate(PersonStanding.Label(fame))), 24, Ui.Accent).name = "MyStanding";
            if (!GameSession.FirstChapterTrial && !S.IsCityLifeTest)
                Ui.Size(Ui.Button(info, GameText.Translate("查看成就"),
                    OpenAchievements, 17, Ui.ButtonBg), 136, 38);

            var condition = MyCard(top, "MyCondition", 0, 320, 1);
            Line(condition, GameText.Translate("身体状态"), 28, Ui.Accent);
            void Meter(UiIcon icon, string label, double value, double max, bool warn = false, double? displayMax = null)
            {
                var row = Ui.Row(condition, 48, 12);
                row.name = "MyStat_" + label;
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var art = Ui.Artwork(row, icon);
                if (art != null) Ui.Size(art, 44, 44);
                Ui.Size(Ui.Label(row, GameText.Translate(label), 20, color: Ui.TextColor), 130, 44);
                Color fill = warn ? Ui.ButtonDanger : value / max <= .45 && icon != UiIcon.Stress ? Ui.ButtonHot : Ui.StatusGreen;
                var bar = Ui.Bar(row, (float)(value / max), fill, 0, 12);
                Ui.Size(bar.rectTransform.parent, flexWidth: 1);
                Ui.Size(Ui.Label(row, $"{value:0} / {displayMax ?? max:0}", 22, TextAnchor.MiddleRight, warn ? Ui.Warn : Ui.TextColor), 116, 44);
            }
            Meter(UiIcon.Hunger, "饱腹", stats.Hunger, 100, stats.Hunger <= 20);
            Meter(UiIcon.Energy, "精力", stats.Energy, Math.Max(1, stats.MaxEnergy), S.EnergyExhausted);
            Meter(UiIcon.Health, "健康", stats.Health, 100, stats.Health <= 25, stats.MaxHealth);
            Meter(UiIcon.Stress, "压力", stats.Stress, 100, stats.Stress >= PlayerStats.HighStressThreshold);
            if (S.EnergyExhausted) Line(condition, LocalizedExhaustion(), 15, Ui.Warn);
            if (S.FluIllUntil > S.Clock.Now.TotalMinutes)
                BuildFluCare(w, body);

            Line(body, GameText.Translate("个人能力"), 28, Ui.Accent);
            var skills = Ui.Row(body, 72, 8);
            Ability("智力", stats.Intelligence.ToString(), UiIcon.Intelligence);
            Ability("魅力", S.EffectiveCharm.ToString(), UiIcon.Charm);
            Ability("动手能力", stats.Skill.ToString(), UiIcon.Hands);
            Ability("体能", stats.Stamina.ToString(), UiIcon.Fitness);
            Ability("名望", fame.ToString("0.#"), UiIcon.Prestige);

            void Ability(string title, string value, UiIcon icon)
            {
                var card = MyCard(skills, title, 0, 72, 1);
                var heading = Ui.Row(card, 48, 12);
                heading.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var art = Ui.Artwork(heading, icon);
                if (art != null) Ui.Size(art, 44, 44);
                Ui.Size(Ui.Label(heading, $"{GameText.Translate(title)}\n<size=24><b>{value}</b></size>", 17), 0, 48, 1);
            }
            var actions = Ui.Row(body, 44, 8);
            Ui.Size(Ui.Button(actions, GameText.Translate("天气与穿衣"), OpenCityClimate, 17), 0, 44, 1);
            var details = HelpLink(actions, "身体详细资料", GameText.Format("欠觉 {0:0.#} 小时 · 营养 {1:0.#}/100 · 心情 {2:0.#}/100\n衣着魅力 +{3} · 现金 {4}\n压力达到 {5:0} 时，到岗表现奖金减少 {6}%。",
                stats.SleepDebt, stats.Nutrition, stats.Mood, S.Outfit.CharmBonus, S.Ledger.Balance,
                PlayerStats.HighStressThreshold, GameSession.HighStressWorkPenalty));
            Ui.Size(details, 0, 44, 1);

            string blocker = WorkbenchAccessReason;
            bool canOpenWorkbench = S.CanUseHomeWorkbench || CanStartWorkbenchSetup;
            string workbenchLabel = GameText.Translate(CanStartWorkbenchSetup ? "安装居家工作台" : "居家工作台");
            if (!CanStartWorkbenchSetup && blocker != null) workbenchLabel += " · " + GameText.Translate(blocker);
            Ui.Size(Ui.Button(actions, workbenchLabel, OpenHomeWorkbench, 17,
                Ui.ButtonHot, canOpenWorkbench), 0, 44, 1).name = "MyHomeWorkbench";
            if (blocker == "回家后可用")
                Ui.Size(Ui.Button(actions, GameText.Translate("回家"), () => { CloseModalWindows(); _ctrl.GoToPlace(S.Home); }, 17), 100, 44);
            BuildPlayerWorkSummary(body, w);
        }

        private void BuildMyFood(Window w, Transform body)
        {
            var pantry = S.Pantry;
            Line(body, GameText.Translate("饮食"), 22, Ui.Accent);
            var stats = Ui.Row(body, 70, 6);
            MyFact(stats, "当前饱腹", $"{S.Player.Hunger:0} / 100");
            MyFact(stats, "电饭锅熟饭", GameText.Format("{0} 碗", pantry.CookedBowls));
            if (pantry.Cooking != null) Line(body, GameText.Format("焖饭剩余 {0} 分钟", pantry.CookMinutesLeft(S.Clock.Now.TotalMinutes)), 17, Ui.Good);
            var ingredients = Ingredients.All.Select(def => (def, count: S.HomeCookingIngredientCount(def.Id)))
                .Where(item => item.count > 0).Select(item => GameText.Format("{0} {1:0.##} 千克", GameText.Translate(item.def.Name), item.count * item.def.WeightKg));
            Para(body, GameText.Format("背包和家中后仓 · 大米 {0:0.##} 千克", S.HomeCookingRiceKg) + string.Concat(ingredients.Select(label => " · " + label)), 17);
            if (S.CanOpenFridge) Ui.Size(Ui.Button(body, GameText.Translate("打开当前冰箱"), OpenFridgeWindow, 17), -1, 38);
            Ui.Size(Ui.Button(body, GameText.Format("自动订餐 · {0}", S.MealDeliveryEnabled
                ? GameText.Format("{0} ¥{1}/餐", GameText.Translate(S.SelectedDeliveryMeal.Name), S.SelectedDeliveryMeal.Price)
                : GameText.Translate("关闭")),
                () => OpenMealDeliverySettings(w), 17), -1, 38);
            HelpLink(body, "用餐与保存说明", "到饭点或饥饿时优先吃现有食物，缺餐时按订餐设置处理。冰箱内永久保存，取出后继续消耗剩余保质期。餐馆可用厨房现有大米和配菜做自己的餐食。");
        }

        private void BuildMyResidence(Window w, Transform body)
        {
            Line(body, GameText.Translate("我的租约与产权"), 22, Ui.Accent);
            bool rented = S.HasResidentialLease(S.Home);
            var residence = MyCard(body, "MyCurrentResidence", -1, 161);
            Line(residence, GameText.Translate("主住处"), 15, Ui.Dim);
            Line(residence, LocalizedPlaceTitle(S.Home.Id) + " · " + GameText.Translate(rented ? "租住中" : "自有"), 23);
            var facts = Ui.Row(residence, 70, 6);
            MyFact(facts, rented ? "周租" : "购入价", rented ? S.CurrentHomeRent.ToString() : Money.FromCents(S.HomePriceCents).ToString());
            MyFact(facts, "水电", GameText.Format("{0}/月", S.HomeUtilities));
            MyFact(facts, "睡眠恢复", $"{S.PrimaryHomeSleepQuality:0.##}×");

            if (rented)
            {
                var expand = Ui.Size(Ui.Button(body, GameText.Translate(_myLeaseExpanded ? "收起当前租约 ▲" : "查看当前租约 ▼"),
                    () => { _myLeaseExpanded = !_myLeaseExpanded; w.Rebuild(); }, 17), -1, 38);
                expand.name = "MyLeaseDetails";
                if (_myLeaseExpanded)
                {
                    Line(body, GameText.Format("签约周租 {0} · 每周日扣款", S.CurrentHomeRent), 17);
                    if (S.NextResidentialRentDay(S.Home) is int day)
                        Line(body, GameText.Format("下次扣租 · {0} 周日", LocalizedDate(new GameDate(day))), 16, Ui.Dim);
                }
            }

            var otherLeases = S.RentedResidences.Where(place => place != S.Home).ToArray();
            if (otherLeases.Length > 0)
            {
                Line(body, GameText.Translate("其他租约"), 19, Ui.Accent);
                foreach (var place in otherLeases)
                {
                    string due = S.NextResidentialRentDay(place) is int day ? GameText.Format(" · 下次扣租 {0} 周日", LocalizedDate(new GameDate(day))) : "";
                    ResidenceRow(place, GameText.Format("{0} · 周租 {1}", GameText.Translate(place.Name), S.SignedResidentialRent(place)) + due);
                }
            }

            Line(body, GameText.Translate("自有住宅"), 19, Ui.Accent);
            var owned = S.ResidentialPlaces.Where(place => place != S.Home)
                .Select(place => (place, property: S.PropertyAt(place.Id))).Where(entry => entry.property != null).ToArray();
            if (!rented) Line(body, LocalizedPlaceTitle(S.Home.Id) + " · " + GameText.Translate("自住"), 17);
            foreach (var (place, property) in owned)
                if (property.UseMode == "vacant")
                    ResidenceRow(place, GameText.Translate(place.Name) + " · " + GameText.Translate("自有空置"));
                else
                    Line(body, GameText.Format("{0} · 出租 · 周租 {1}", GameText.Translate(place.Name), Money.FromCents(property.WeeklyRentCents)), 17);
            if (rented && owned.Length == 0) Line(body, GameText.Translate("暂无"), 16, Ui.Dim);
            if (S.HomeVisits.Any(visit => visit.Working))
                Ui.Size(Ui.Button(body, GameText.Translate("在家等维修完成"), () => { S.WaitForRepair(); w.Rebuild(); }, 17, Ui.ButtonHot, _ctrl.InHome), -1, 38);

            void ResidenceRow(Place place, string caption)
            {
                var row = Ui.Row(body, 40, 8);
                Ui.Size(Ui.Label(row, caption, 17), 0, 40, 1);
                string blocker = _ctrl.Placing ? "完成装修后可以切换主住处" : S.PrimaryResidenceBlocker(place);
                var button = Ui.Size(Ui.Button(row, GameText.Translate("设为主住处"), () => ConfirmPrimaryResidence(w, place), 16, Ui.ButtonBg,
                    blocker == null), 148, 36);
                button.name = "SetPrimaryResidence_" + place.Id;
                if (blocker != null) button.Tip(GameText.Translate(blocker));
            }
        }

        private void ConfirmPrimaryResidence(Window owner, Place place)
        {
            OpenWindow("设为主住处", 620, 340, w =>
            {
                string retained = S.HasResidentialLease(S.Home) ? "保留原租约，继续按原租金扣款。" : "保留产权，仍可入住。";
                Para(w.Content, $"把{place.Name}设为主住处？{S.HomeTitle}{retained}", 19);
                Para(w.Content, "各套住宅的家具和后仓留在原地址。底栏的回家目的地会随主住处更新。", 17, Ui.Dim);
                var row = Ui.Row(w.Content, 44, 8);
                Ui.Size(Ui.Button(row, "取消", w.Close, 17, Ui.ButtonSecondary), 0, 42, 1);
                Ui.Size(Ui.Button(row, "确认切换", () =>
                {
                    if (!S.SetPrimaryResidence(place)) return;
                    _myLeaseExpanded = false;
                    RefreshShortcutMenus();
                    RefreshHomeDockVisibility(force: true);
                    w.Close();
                    owner.Rebuild();
                }, 17, Ui.ButtonHot), 0, 42, 1);
            }, fitContent: true);
        }

        private static string FurnitureLabel(string id, int count)
        {
            FurnitureDef d = FurnitureCatalog.Get(id);
            string n = d == null ? id : d.Name;
            return count > 1 ? $"{n}×{count}" : n;
        }

        private static bool IsHonorFurnitureKey(string key) =>
            key.StartsWith("furn:", StringComparison.Ordinal) && FurnitureCatalog.Get(key.Substring(5))?.Honor == true;

        private static string ParcelName(Parcel p)
        {
            switch (p.Kind)
            {
                case ParcelKind.Furniture: return FurnitureLabel(p.Id, p.Count);
                case ParcelKind.Outfit: return Outfits.Get(p.Id)?.Name ?? p.Id;
                case ParcelKind.Gift: return Gifts.Get(p.Id)?.Name ?? p.Id;
                default: return "大米 5 千克" + (p.Count > 1 ? "×" + p.Count : "");
            }
        }

        // ---------- 开始摆放 ----------

        /// <summary>后仓 / 临时存放里的家具点“摆出来”：进摆放模式，手里直接拿着这件。</summary>
        private void PlaceFromStorage(bool shop, string furnitureId)
        {
            StartPlacement(shop, furnitureId);
        }

        private void StartPlacement(bool shop, string furnitureId = null)
        {
            void Begin()
            {
                if (_ctrl.BeginPlacement(shop) && furnitureId != null) _ctrl.SelectStock(furnitureId);
            }
            if (!shop)
            {
                Begin();
                return;
            }
            if (S.IsRenovating)
            {
                Begin();
                return;
            }
            if (!S.ShopFitted)
            {
                // 毛坯铺子本来就没开张，不用再确认
                if (!S.BeginRenovation()) return;
                Begin();
                return;
            }
            OpenWindow("歇业装修", 640, 380, w =>
            {
                bool guided = S.OpeningRenovationStep == OpeningRenovationLesson.StartPlacement;
                Ui.Size(Ui.Label(w.Content, "店里要改造，得歇业装修一天：\n· 现在起店今天不再营业，已经在店里排队的客人也不再接待；\n· 装修期间可以随便摆放、挪动、收起店里的摆设；\n· 明天早上恢复营业。", 19, TextAnchor.UpperLeft), -1, 200);
                RectTransform row = Ui.Row(w.Content, 52);
                var confirm = Ui.Size(Ui.Button(row, "确认歇业，开始装修", () =>
                {
                    if (!S.BeginRenovation()) return;
                    w.Close();
                    Begin();
                }, 19, Ui.ButtonHot), 300);
                if (guided)
                {
                    _openingRenovationConfirmWindow = w;
                    _openingRenovationConfirmButton = confirm;
                }
                Ui.Size(Ui.Button(row, "再想想", w.Close, 19, Ui.ButtonSecondary), 140);
            });
        }

        // ---------- 网购 ----------

        private int _onlineTab;

        public void OpenOnlinePanel() => OpenOnlinePanel(null);

        private string OnlineDeliveryName(OwnedShop shop) =>
            shop == null ? GameText.Translate("家里") : S.ShopTitle(shop, GameText.Render);

        private void OpenOnlinePanel(OwnedShop preferredShop)
        {
            string appBlock = S.AppBlocker(PhoneApps.Shop);
            if (appBlock != null)
            {
                Toast(appBlock);
                return;
            }
            OwnedShop destination = preferredShop ?? S.LastPurchaseDeliveryShop;
            OpenPhoneAppWindow("网购", w =>
            {
                ShowAvailableCash(w);
                RectTransform tabs = Ui.Row(w.Content, 46);
                string[] names = { "家具", "店里摆设", "衣服", "礼品", "大米", "电脑配件" };
                for (int i = 0; i < names.Length; i++)
                {
                    int tab = i;
                    Ui.Size(Ui.Button(tabs, GameText.Translate(names[i]), () =>
                    {
                        _onlineTab = tab;
                        w.Rebuild();
                    }, 18, Ui.SelectedButton(_onlineTab == tab)), 130);
                }
                var destinations = new OwnedShop[] { null }.Concat(S.MyShops).ToArray();
                int selected = Array.IndexOf(destinations, destination);
                if (selected < 0) { destination = null; selected = 0; }
                var delivery = Ui.Row(w.Content, 42, 8);
                Ui.Size(Ui.Label(delivery, GameText.Translate("送到"), 17), 92);
                Ui.Size(Ui.Choice(delivery, destinations.Select(OnlineDeliveryName), selected,
                    index => { destination = destinations[index]; w.Rebuild(); }, fitWidth: true), height: 40).name = "OnlineDeliveryDestination";
                Ui.Size(Ui.Label(delivery, _onlineTab == 5 ? GameText.Translate("次日 10:00 送达") : GameText.Format("{0} 天后送达", GameSession.DeliveryDays),
                    16, color: Ui.Dim), -1, -1, 1);
                if (_onlineTab == 5) { BuildOnline(w, destination); return; }
                BuildOnlineParcels(w, destination);
            });
        }

        // ---------- 家具城、农贸市场 ----------

        private void OpenMall(Place p)
        {
            OpenPlaceWindow(p, BuildCarryStore, StoreWindowWidth, 960);
        }

        private readonly Dictionary<string, string> _shopTabs = new Dictionary<string, string>();

        /// <summary>店里货品分类的标签栏（窗口最上面），返回当前选中的那一类；每家店各记各的。</summary>
        private string ShopTabs(Window w, Place p, IList<string> tabs, string fallback = null, string filterKey = null,
            string label = null, Func<string, int> badge = null, Func<string, string> hint = null)
        {
            string key=filterKey==null?p.Id:p.Id+":"+filterKey;
            if (!_shopTabs.TryGetValue(key, out string cur)) cur = fallback;
            if (!tabs.Contains(cur)) cur = tabs[0];
            _shopTabs[key] = cur;
            RectTransform bar = Ui.Row(w.Content, 42, 6);
            if(label!=null)
            {
                var caption = Ui.Label(bar, GameText.Translate(label), 17, TextAnchor.MiddleLeft, Ui.Dim);
                Ui.Size(caption, Mathf.Max(52, caption.preferredWidth + 10));
            }
            foreach (string t in tabs)
            {
                string tab = t;
                bool on = tab == cur;
                var b = Ui.Button(bar, GameText.Translate(tab), () =>
                {
                    _shopTabs[key] = tab;
                    if (!on)
                    {
                        w.ResetScrollOnRebuild = true;
                        w.Rebuild();
                    }
                }, 17, Ui.SelectedButton(on));
                b.name = "ShopTab_" + (filterKey==null?"":filterKey+"_") + tab;
                var caption = b.GetComponentInChildren<Text>();
                int count = badge?.Invoke(tab) ?? 0;
                Ui.Size(b, Mathf.Max(52, caption.preferredWidth + 24 + (count > 0 ? 23 : 0)), 42)
                    .GetComponent<LayoutElement>().minWidth = 48;
                caption.rectTransform.Anchor(0, 0, 1, 1, 6, 3, count > 0 ? 28 : 6, 3);
                caption.horizontalOverflow = HorizontalWrapMode.Overflow;
                caption.verticalOverflow = VerticalWrapMode.Overflow;
                caption.gameObject.AddComponent<ShopTabCaptionFit>().Caption = caption;
                if (count > 0)
                {
                    var dot = Ui.Panel(b.transform, "MissingOpeningFurniture", Ui.ButtonDanger);
                    dot.rectTransform.Anchor(1, .5f, 1, .5f, -27, -10, 7, -10);
                    Ui.Round(dot);
                    dot.raycastTarget = false;
                    Ui.Label(dot.transform, count.ToString(), 15, TextAnchor.MiddleCenter, Color.white).rectTransform.Fill();
                }
            }
            if (hint?.Invoke(cur) is string note) Line(w.Content, note, 16, Ui.Accent);
            return cur;
        }

        // A filter label has one line. Measure against the width assigned by the row after layout.
        private sealed class ShopTabCaptionFit : MonoBehaviour
        {
            public Text Caption;

            private void OnRectTransformDimensionsChange()
            {
                if (Caption == null || Caption.rectTransform.rect.width <= 0) return;
                float width = Caption.rectTransform.rect.width;
                var settings = Caption.GetGenerationSettings(Vector2.zero);
                var measure = Caption.cachedTextGeneratorForLayout;
                int size = 17;
                for (; size > 1; size--)
                {
                    settings.fontSize = size;
                    if (measure.GetPreferredWidth(Caption.text, settings) / Caption.pixelsPerUnit <= width) break;
                }
                if (Caption.fontSize != size) Caption.fontSize = size;
            }
        }

        /// <summary>货品列表：至少 minHeight 高，窗口里剩下的高度都给它（购物车空着时就很长）。</summary>
        private static RectTransform GoodsList(Transform parent, float minHeight = 220)
        {
            RectTransform list = Ui.Scroll(parent, minHeight);
            ((RectTransform)list.parent.parent).GetComponent<LayoutElement>().flexibleHeight = 1;
            return list;
        }

        private static Color CellFree => Ui.PanelBg2;

        /// <summary>以前寄存在店里的货：自己来搬（装不下就分几趟），或者全叫货车送回家。</summary>
        private void BuildMallStash(Window w, RectTransform stash)
        {
            ShowAvailableCash(w);
            Line(stash, $"寄存在店里的货（已付过钱，不过期）{S.MallStashCount} 件，共 {S.MallStashKg:0.##} 千克", 17, Ui.Accent);
            foreach (MallCartLine l in S.MallStash.ToList())
            {
                FurnitureDef d = FurnitureCatalog.Get(l.Id);
                RectTransform row = Ui.Row(stash, 40);
                ItemPortrait(row, "furn:" + l.Id, 34);
                Ui.Size(Ui.Label(row, $"{d.Name} ×{l.Count}　<size=15><color=#655E52>每件 {d.WeightKg:0.##} 千克</color></size>", 17), -1, -1, 1);
                bool fits = d.WeightKg <= S.FreeKg + 1e-9;
                Ui.Size(Ui.Button(row, fits ? "搬走 1 件" : "装不下", () =>
                {
                    S.TakeFromStash(l.Id);
                    w.Rebuild();
                }, 16, Ui.ButtonBg, fits), 110);
            }
            RectTransform bar = Ui.Row(stash, 44, 8);
            Ui.Size(Ui.Button(bar, "能搬的全搬走", () =>
            {
                S.TakeStashWhatFits();
                w.Rebuild();
            }, 17, Ui.ButtonHot), 170);
            Ui.Size(Ui.Button(bar, $"全部叫货车送到{S.DeliveryName}（{S.StashTruckFee}，{S.StashTrucksNeeded} 辆）", () =>
            {
                S.CallTruckForStash();
                w.Rebuild();
            }, 17, Ui.ButtonBg, S.Ledger.Balance.Cents >= S.StashTruckFee.Cents), -1, -1, 1);
        }

        private void MallRow(Window w, RectTransform list, FurnitureDef def)
        {
            RectTransform row = Ui.Row(list, 80);
            Ui.Size(ProductText(row, ProductLabel(def.Name, def.WeightKg, GameText.Translate(def.Description)), 18), -1, -1, 1);
            Ui.Size(Ui.Label(row, def.Price.ToString(), 19, TextAnchor.MiddleLeft, Ui.Good), 90);
            int have = S.FurnitureOwnedUnplaced(def.Id);
            int placedShop = S.ShopLayout.Count(p => p.Id == def.Id) + S.HomeLayout.Count(p => p.Id == def.Id);
            string haveText = (have > 0 ? $"已有 ×{have}" : "") + (have > 0 && placedShop > 0 ? "\n" : "") + (placedShop > 0 ? $"已摆 ×{placedShop}" : "");
            Ui.Size(Ui.Label(row, haveText, 14, TextAnchor.MiddleLeft, Ui.Dim), 80);
            CartAddButton(w, row, "furn:" + def.Id, () => S.CartAddFurniture(def.Id), "加入购物车", 160);
        }

        private void BuildTobacco(Window w, Place p)
        {
            BuildCarryStore(w,p);
        }

        private static string TobaccoTab(GiftDef g) =>
            Gifts.IsCigarette(g.Id) ? "烟" : "饮料点心";

        private void ShopGiftRow(Window w, RectTransform list, GiftDef def, bool open)
        {
            RectTransform row = Ui.Row(list, 80);
            Ui.Size(ProductText(row, ProductLabel(def.Name, def.WeightKg, def.Description), 18), -1, -1, 1);
            Ui.Size(Ui.Label(row, S.CityGoodsRetailPrice(def).ToString(), 19, TextAnchor.MiddleLeft, Ui.Good), 90);
            int have = S.Backpack.GiftCount(def.Id);
            Ui.Size(Ui.Label(row, have > 0 ? $"背包 ×{have}" : "", 15, TextAnchor.MiddleLeft, Ui.Dim), 80);
            CartAddButton(w, row, "gift:" + def.Id, () => S.CartAddGift(def.Id), "加入购物车", 150, open);
        }

        private bool TryOpenSignHelp(Place place, string activityId = null)
        {
            var activity = S.SignHelpAt(place);
            if (activity == null || S.CurrentPlace != place) return false;
            bool inArrivalWindow = System.Math.Abs(S.Clock.Now.TotalMinutes - activity.ScheduledStart) <= GameSession.CityArrivalWindowMinutes;
            if (activityId != null ? activityId != activity.Id : activity.State != CityActivityPhase.Running && !inArrivalWindow)
                return false;

            S.PrepareVenueCompanions(place, activity.Id);
            OpenSignHelp(activity);
            return true;
        }

        /// <summary>这家店卖的店铺设备（收款码、空调……）：买了当场装到自己店里。</summary>
        private void UpgradeSaleRows(Window w, Transform parent, string business)
        {
            Line(parent, "—— 给你的店添设备（买了当天装好）——", 18, Ui.Accent);
            foreach (ShopUpgradeDef u in ShopUpgrades.SoldBy(business))
            {
                bool owned = S.HasUpgrade(u.Id);
                string blocker = owned ? null : S.UpgradeBlocker(u);
                RectTransform row = Ui.Row(parent, blocker != null ? 96 : 76);
                string tail = blocker != null ? $"\n<size=15><color=#9C4634>{blocker}</color></size>" : "";
                Ui.Size(Ui.Label(row, $"{u.Name}\n<size=15><color=#655E52>购买后安装，不占背包</color></size>\n<size=15>{u.Description}</size>{tail}", 17), 400);
                Ui.Size(Ui.Label(row, u.Price.ToString(), 19, TextAnchor.MiddleLeft, Ui.Good), 90);
                Ui.Size(Ui.Button(row, owned ? "已装好" : "买", () =>
                {
                    S.BuyUpgrade(u.Id);
                    w.Rebuild();
                }, 17, Ui.ButtonHot, !owned && blocker == null), 80);
            }
        }

        private static string GiftLabel(NpcDef n)
        {
            return n.GiftItemId == null ? $"请{n.GiftName} {n.GiftPrice}" : $"送{n.GiftName}";
        }

        // ---------- 摆放模式面板 ----------

        internal const float HomeDockWidth = 430f;
        private Button _homeDockToggle, _homePlacementConfirm, _homePlacementFinish;
        private RectTransform _homeDock, _homeDockContent, _homeDockFurnitureList;
        private Text _homeDockToggleLabel, _homeDockTitle, _homeDockTenure, _homePlacementStatus;
        private Text _homeIndoorTemperature, _homeThermalFeeling, _homeClimateEquipment, _homeSleepRecovery, _homeSleepStamina;
        private Image _homeThermalBadge;
        private readonly Text[] _homeSleepEffectLabels = new Text[3];
        private readonly string[] _homeSleepEffectTitles = new string[3];
        private readonly string[] _homeSleepEffectReasons = new string[3];
        private static readonly string[] HomeSleepEffectNames = { "压力", "心情", "健康" };
        private bool _homeDockCollapsed;
        private GameSession _homeDockSession;
        private string _homeDockResidence;
        private KeyValuePair<string, int>[] _homeDockStored = Array.Empty<KeyValuePair<string, int>>();
        private bool HomeDockOpen => _homeDock != null && _homeDock.gameObject.activeSelf;
        private bool EditingResidence => _ctrl.Placing && !_ctrl.PlacingShop;
        private bool HomeDockAvailable => S.CanDecorateCurrentResidence && !MainMenuOpen && !S.IsGameOver
            && !S.IsWorking && !OpeningMealRestricted && !ExpoHudOpen && !_ctrl.PlacingShop;

        private void BuildHomeDockToggle(Transform parent)
        {
            _homeDockToggle = Ui.Button(parent, GameText.Translate("收起住处面板 ▲"), () =>
            {
                _homeDockCollapsed = HomeDockOpen;
                RefreshHomeDockVisibility();
            }, 17);
            _homeDockToggle.name = "HomeDockToggle";
            _homeDockToggleLabel = _homeDockToggle.GetComponentInChildren<Text>();
            ((RectTransform)_homeDockToggle.transform).Anchor(1, 1, 1, 1, -200, -112, 12, 74);
            _homeDockToggle.gameObject.SetActive(false);
        }

        private void RefreshHomeDockVisibility(bool force = false)
        {
            string residence = S.CanDecorateCurrentResidence ? S.CurrentPlace.Id : null;
            if (_homeDockSession != S || _homeDockResidence != residence)
            {
                _homeDockSession = S;
                _homeDockResidence = residence;
                _homeDockCollapsed = S.StreetOpening && !S.HasShop;
                force = true;
            }
            bool visible = HomeDockAvailable && !_ctrl.Placing;
            if (_homeDockToggle.gameObject.activeSelf != visible) _homeDockToggle.gameObject.SetActive(visible);
            bool showDock = visible && !_homeDockCollapsed;
            if (showDock && _homeDock == null) BuildHomeDock();
            bool changed = _homeDock != null && _homeDock.gameObject.activeSelf != showDock;
            if (changed) _homeDock.gameObject.SetActive(showDock);
            if (visible) _homeDockToggleLabel.text = GameText.Translate(showDock ? "收起住处面板 ▲" : "展开住处面板 ▼");
            if (showDock && (changed || force)) RefreshHomeDock(force: true);
        }

        private void BuildHomeDock()
        {
            _homeDock = Ui.FlatPanel(_dockCanvas.transform, "HomeDock", Ui.PanelBg).rectTransform
                .Anchor(1, 0, 1, 1, -HomeDockWidth, HudTravelTop + 6, 10, 120);
            var header = Ui.Panel(_homeDock, "HomeDockHeader", Ui.Chrome).rectTransform.Anchor(0, 1, 1, 1, 0, -76, 0, 0);
            var homeIcon = Ui.Artwork(header, UiIcon.Home);
            if (homeIcon != null) homeIcon.rectTransform.Anchor(0, 1, 0, 1, 12, -44, -48, 8);
            Ui.Label(header, GameText.Translate("<b>我的住处</b>"), 28).rectTransform.Anchor(0, 1, 1, 1, homeIcon == null ? 13 : 59, -46, 102, 7);
            _homeDockTitle = Ui.Label(header, "", 17, color: Ui.Dim);
            _homeDockTitle.rectTransform.Anchor(0, 1, 1, 1, 13, -67, 102, 37);
            _homeDockTitle.resizeTextForBestFit = true;
            _homeDockTitle.resizeTextMinSize = 15;
            _homeDockTitle.resizeTextMaxSize = 17;
            _homeDockTenure = Ui.Label(header, "", 15, TextAnchor.MiddleRight, Ui.Good);
            _homeDockTenure.rectTransform.Anchor(1, 1, 1, 1, -98, -43, 13, 8);
            _homeDockContent = Ui.Scroll(_homeDock);
            ((RectTransform)_homeDockContent.parent.parent).Anchor(0, 0, 1, 1, 5, 53, 5, 78);
            _homeDockContent.GetComponent<VerticalLayoutGroup>().spacing = 10;
            BuildHomeEnvironmentCards();
            Ui.Size(Ui.Button(_homeDockContent, GameText.Translate("开始装修"), () => StartPlacement(false), 18, Ui.ButtonHot), -1, 44)
                .name = "HomeDockBeginPlacement";
            _homeDockFurnitureList = Ui.Rect(_homeDockContent, "HomeDockFurnitureList");
            Ui.VList(_homeDockFurnitureList, 4, 0);
            var details = Ui.Button(_homeDock, GameText.Translate("查看我的住处资料 ›"), () => OpenMyPanel(MyPage.Residence), 17);
            details.name = "HomeDockResidence";
            ((RectTransform)details.transform).Anchor(0, 0, 1, 0, 10, 8, 10, -45);
            RefreshHomeDock(force: true);
        }

        private void RefreshHomeDock(bool force = false)
        {
            if (!HomeDockOpen || !S.CanDecorateCurrentResidence) return;
            RefreshHomeEnvironmentCards();
            var stored = S.FurnitureToPlaceList(false).Where(entry => entry.Value > 0 && FurnitureCatalog.Get(entry.Key) != null).ToArray();
            string title = LocalizedPlaceTitle(S.CurrentPlace.Id);
            string tenure = GameText.Translate(S.HasResidentialLease(S.CurrentPlace) ? "租住中" : "自有");
            if (!force && _homeDockStored.SequenceEqual(stored)
                && _homeDockTitle.text == title && _homeDockTenure.text == tenure) return;
            _homeDockStored = stored;
            _homeDockTitle.text = title;
            _homeDockTenure.text = tenure;
            var scroll = _homeDockContent.parent.parent.GetComponent<ScrollRect>();
            float previousScroll = scroll.verticalNormalizedPosition;
            Ui.Clear(_homeDockFurnitureList);
            BuildHomeFurnitureList(_homeDockFurnitureList, stored, editing: false);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = previousScroll;
        }

        private void BuildHomeEnvironmentCards()
        {
            var environment = HomeSummaryCard("室内环境", 154);
            var temperatureLabel = Ui.Label(environment, "估算室温", 17, TextAnchor.MiddleCenter);
            temperatureLabel.rectTransform.Anchor(0, 1, .5f, 1, 8, -66, 0, 42);
            _homeIndoorTemperature = Ui.Label(environment, "", 34, TextAnchor.MiddleCenter);
            _homeIndoorTemperature.rectTransform.Anchor(0, 1, .5f, 1, 8, -108, 0, 66);
            Ui.Label(environment, "体感", 17, TextAnchor.MiddleCenter).rectTransform.Anchor(.5f, 1, 1, 1, 0, -66, 8, 42);
            _homeThermalBadge = Ui.Panel(environment, "HomeThermalBadge", Ui.ButtonHot);
            _homeThermalBadge.rectTransform.Anchor(.75f, 1, .75f, 1, -44, -103, -44, 69);
            _homeThermalFeeling = Ui.Label(_homeThermalBadge.transform, "", 18, TextAnchor.MiddleCenter, Color.white);
            _homeThermalFeeling.rectTransform.Fill();
            Ui.Panel(environment, "HomeClimateDivider", Ui.FlatWellEdge).rectTransform.Anchor(0, 1, 1, 1, 14, -114, 14, 113);
            _homeClimateEquipment = Ui.Label(environment, "", 16, color: Ui.Dim);
            _homeClimateEquipment.rectTransform.Anchor(0, 0, 1, 0, 14, 4, 12, -34);

            var sleep = HomeSummaryCard("本次睡眠预估", 112, "居住影响 · 按睡满 6 小时估算");
            for (int i = 0; i < HomeSleepEffectNames.Length; i++)
            {
                int effect = i;
                var tile = Ui.Panel(sleep, "HomeSleepEffect" + i, Ui.PanelBg);
                tile.rectTransform.Anchor(i / 3f, 0, (i + 1) / 3f, 0, i == 0 ? 5 : 2, 5, i == 2 ? 5 : 2, -46);
                var label = Ui.Label(tile.transform, "", 19, TextAnchor.MiddleCenter);
                label.rectTransform.Fill(2);
                _homeSleepEffectLabels[i] = label;
                tile.Tip(() => _homeSleepEffectReasons[effect]);
                var target = tile.GetComponent<TipTarget>();
                target.Heading = () => _homeSleepEffectTitles[effect];
                target.LeftOf = _homeDock;
                target.Highlight = tile;
                target.HoverColor = Ui.ButtonBg;
            }
            for (int i = 1; i <= 2; i++)
                Ui.Panel(sleep, "HomeSleepEffectDivider", Ui.FlatWellEdge).rectTransform
                    .Anchor(i / 3f, 0, i / 3f, 0, 0, 12, -1, -41);

            var furniture = HomeSummaryCard("家具加成合计", 145);
            _homeSleepRecovery = HomeSummaryValue(furniture, "精力恢复", 72);
            _homeSleepStamina = HomeSummaryValue(furniture, "体能成长进度", 108);
            _homeSleepStamina.Tip(() =>
                $"累计进度 {S.ResidenceSleepStaminaTenths / 10d:0.0}/1。舒适睡满 6 小时后，弹簧床 +0.1，乳胶床垫 +0.2。累计 1 点进度，体能 +1。");
            Ui.Label(furniture, "每天最多结算 1 次", 15, color: Ui.Dim)
                .rectTransform.Anchor(0, 0, 1, 0, 14, 5, 12, -33);
        }

        private RectTransform HomeSummaryCard(string title, float height, string subtitle = null)
        {
            var card = Ui.Size(Ui.FlatPanel(_homeDockContent, title, Ui.PanelBg, Ui.FlatWellEdge), -1, height).rectTransform;
            var header = Ui.Panel(card, "SectionHeader", Ui.Chrome).rectTransform
                .Anchor(0, 1, 1, 1, 1, subtitle != null ? -61 : -38, 1, 1);
            Ui.Label(header, $"<b>{title}</b>", 20, color: Color.white).rectTransform
                .Anchor(0, 1, 1, 1, 12, -36, 10, 2);
            if (subtitle != null)
                Ui.Label(header, subtitle, 16, color: Color.white).rectTransform.Anchor(0, 0, 1, 0, 12, 2, 10, -25);
            return card;
        }

        private static Text HomeSummaryValue(RectTransform card, string label, int bottom)
        {
            Ui.Label(card, label, 18).rectTransform.Anchor(0, 1, .65f, 1, 14, -bottom, 4, bottom - 33);
            var value = Ui.Label(card, "", 19, TextAnchor.MiddleRight);
            value.rectTransform.Anchor(.65f, 1, 1, 1, 0, -bottom, 14, bottom - 33);
            Ui.Panel(card, "HomeSummaryDivider", Ui.FlatWellEdge).rectTransform.Anchor(0, 1, 1, 1, 14, -bottom - 1, 14, bottom);
            return value;
        }

        private void RefreshHomeEnvironmentCards()
        {
            var environment = S.ResidenceEnvironment();
            var effects = S.ForecastResidenceSleep();
            bool comfortable = environment.Comfort == GameSession.ResidenceComfort.Comfortable;
            _homeIndoorTemperature.text = $"<b>{environment.Indoor:0.#}°C</b>";
            _homeThermalFeeling.text = $"<b>{(comfortable ? "舒适" : environment.Comfort == GameSession.ResidenceComfort.Hot ? "偏热" : "偏冷")}</b>";
            _homeThermalBadge.color = comfortable ? Ui.Good : Ui.ButtonHot;
            _homeClimateEquipment.text = environment.Aircon ? "空调已生效"
                : environment.Fan && environment.Felt < environment.Indoor ? $"风扇已生效 · 体感 {environment.Felt:0.#}°C"
                : environment.Fan ? "风扇可用"
                : environment.BrokenFan ? "风扇未修好" : "室温随天气变化";
            _homeSleepRecovery.text = $"<b>×{S.HomeSleepQuality:0.00}</b>";
            _homeSleepStamina.text = $"<b>{(effects.StaminaTenths == 0 ? "+0" : $"+{effects.StaminaTenths / 10d:0.0}")}</b>";

            SetHomeSleepEffect(0, effects.Stress);
            SetHomeSleepEffect(1, effects.Mood);
            SetHomeSleepEffect(2, effects.Health);

            if (effects.AlreadySettled)
            {
                for (int i = 0; i < _homeSleepEffectReasons.Length; i++)
                    _homeSleepEffectReasons[i] = "预计醒来的那天已经结算过居住影响。";
                return;
            }

            string thermalReason = effects.Comfort == GameSession.ResidenceComfort.Hot ? "室内持续闷热" : "室内持续偏冷";
            string extremeReason = effects.Comfort == GameSession.ResidenceComfort.Hot
                ? $"体感达到 {GameSession.ResidenceExtremeHotThreshold}°C 并持续 4 小时"
                : $"体感低于 {GameSession.ResidenceExtremeColdThreshold}°C 并持续 4 小时";
            string improve = effects.Comfort == GameSession.ResidenceComfort.Hot && environment.BrokenFan && !environment.Fan && !environment.Aircon
                ? "\n\n修好风扇可缓解闷热。" : "";
            string stressReason = effects.ClimateStress switch
            {
                1 => $"{thermalReason}　+1" + (effects.BedStress == 0 ? "" : effects.OnFloor ? "\n睡地板加重不适　+1" : "\n硬板床加重不适　+1"),
                -1 => "在舒适环境中睡满 6 小时　−1",
                _ => "预计这次睡眠的冷热未持续到影响压力。"
            };
            _homeSleepEffectReasons[0] = stressReason + improve + "\n\n这里显示居住影响。睡眠本身还会缓解压力。";
            _homeSleepEffectReasons[1] = effects.Mood switch
            {
                -1 => $"{thermalReason}　−1" + improve,
                1 => "在舒适环境中睡满 6 小时　+1",
                _ => "预计这次睡眠没有达到影响心情的条件。"
            };
            _homeSleepEffectReasons[2] = effects.Extreme
                ? $"{extremeReason}　−1"
                : "预计极冷或极热未持续 4 小时，居住环境不会扣健康。";
        }

        private void SetHomeSleepEffect(int index, int change)
        {
            string amount = change > 0 ? $"+{change}" : change < 0 ? $"−{-change}" : "0";
            var color = change == 0 ? Ui.Dim : (index == 0 ? change > 0 : change < 0) ? Ui.Warn : Ui.Good;
            string name = HomeSleepEffectNames[index];
            _homeSleepEffectTitles[index] = $"<b>{name} {amount}</b>";
            _homeSleepEffectLabels[index].text = $"{name} <color=#{ColorUtility.ToHtmlStringRGB(color)}><b>{amount}</b></color>";
        }

        private RectTransform _homePlacementPanel, _homePlacementContent;
        private Text _homePlacementTitle;

        private void BuildHomePlacementPanel()
        {
            _homePlacementPanel = Ui.Panel(_dockCanvas.transform, "HomePlacementPanel", Ui.PanelBg).rectTransform;
            var header = Ui.Panel(_homePlacementPanel, "HomePlacementHeader", Ui.Chrome).rectTransform
                .Anchor(0, 1, 1, 1, 0, -76, 0, 0);
            Ui.Label(header, "<b>住宅装修</b>", 22).rectTransform.Anchor(0, 1, 1, 1, 13, -40, 13, 7);
            _homePlacementTitle = Ui.Label(header, "", 17, color: Ui.Dim);
            _homePlacementTitle.rectTransform.Anchor(0, 1, 1, 1, 13, -67, 13, 37);
            _homePlacementContent = Ui.Scroll(_homePlacementPanel);
            ((RectTransform)_homePlacementContent.parent.parent).Anchor(0, 0, 1, 1, 5, 57, 5, 78);
            _homePlacementFinish = Ui.Button(_homePlacementPanel, "完成装修", _ctrl.FinishHomePlacement, 17, Ui.ButtonHot);
            _homePlacementFinish.name = "HomeDockFinishPlacement";
            ((RectTransform)_homePlacementFinish.transform).Anchor(0, 0, 1, 0, 10, 8, 10, -48);
        }

        private void RefreshHomePlacementPanel()
        {
            _homePlacementTitle.text = S.CurrentPlace.Name;
            var scroll = _homePlacementContent.parent.parent.GetComponent<ScrollRect>();
            float previousScroll = scroll.verticalNormalizedPosition;
            Ui.Clear(_homePlacementContent);
            _homePlacementStatus = null;
            _homePlacementConfirm = null;
            if (_ctrl.PlaceId != null)
            {
                Line(_homePlacementContent, (_ctrl.PlaceHoldsPlaced ? "移动 · " : "摆放 · ") + FurnitureLabel(_ctrl.PlaceId, 1), 18, Ui.Accent);
                _homePlacementStatus = Line(_homePlacementContent, "", 16, Ui.Dim);
                Ui.Size(_homePlacementStatus, -1, 40);
                var actions = Ui.Row(_homePlacementContent, 36, 4);
                Ui.Size(Ui.Button(actions, "旋转（R）", _ctrl.RotateGhost, 15), 86, 36);
                _homePlacementConfirm = Ui.Size(Ui.Button(actions, _ctrl.PlaceHoldsPlaced ? "确认移动" : "确认摆放",
                    _ctrl.ConfirmHomeFurniturePlacement, 16, Ui.ButtonHot), 0, 36, 1);
                _homePlacementConfirm.name = "HomeDockConfirmPlacement";
                Ui.Size(Ui.Button(actions, "取消", _ctrl.CancelPlacementSelection, 15, Ui.ButtonSecondary), 60, 36).name = "HomeDockCancelPlacement";
            }
            else
            {
                Para(_homePlacementContent, "点击房间里的家具可移动，选中后按 X 收纳。", 15, Ui.Dim);
            }

            var history = Ui.Row(_homePlacementContent, 36, 5);
            Ui.Size(Ui.Button(history, "撤销 Ctrl+Z", () => _ctrl.UndoPlacement(), 14, Ui.ButtonBg, S.CanUndoLayout), 0, 36, 1);
            Ui.Size(Ui.Button(history, "重做 Ctrl+Y", () => _ctrl.UndoPlacement(true), 14, Ui.ButtonBg, S.CanRedoLayout), 0, 36, 1);
            BuildHomeFurnitureList(_homePlacementContent, S.FurnitureToPlaceList(false)
                .Where(entry => entry.Value > 0 && FurnitureCatalog.Get(entry.Key) != null).ToArray(), editing: true);
            _homePlacementFinish.GetComponentInChildren<Text>().text = _ctrl.PlaceId == null ? "完成装修"
                : _ctrl.PlaceHoldsPlaced ? "移动并完成" : "摆放并完成";
            UpdateHomePlacementStatus();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = _ctrl.PlaceId != null ? 1 : previousScroll;
        }

        private void BuildHomeFurnitureList(RectTransform parent, KeyValuePair<string, int>[] stored, bool editing)
        {
            Line(parent, $"可摆放家具  ·  {stored.Sum(entry => entry.Value)} 件", 17, Ui.Dim);
            foreach (var entry in stored)
            {
                string id = entry.Key;
                var def = FurnitureCatalog.Get(id);
                var row = HomeDockFurnitureRow(parent, id, GameText.Translate(FurnitureLabel(id, entry.Value)), editing && _ctrl.PlaceId == id && !_ctrl.PlaceHoldsPlaced);
                if (def?.Honor == true) DialoguePill(row, GameText.Translate("荣誉"), 15, Ui.SelectionSurface, Ui.Accent);
                var place = Ui.Size(Ui.Button(row, GameText.Translate("摆放"), () =>
                {
                    if (editing) _ctrl.SelectStock(id);
                    else StartPlacement(false, id);
                }, 16, Ui.ButtonBg), 74, 34);
                place.name = "HomeDockPlace_" + id;
                if (def?.Honor == true) place.Tip(() => HonorFurnitureTip(def));
            }
        }

        private RectTransform HomeDockFurnitureRow(RectTransform parent, string id, string label, bool selected)
        {
            var row = Ui.Row(parent, 40, 5);
            var background = row.gameObject.AddComponent<Image>();
            background.color = selected ? Ui.ButtonBg : Ui.PanelBg2;
            background.raycastTarget = false;
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(8, 5, 0, 0);
            layout.childForceExpandHeight = false;
            ItemPortrait(row, "furn:" + id, 34);
            Ui.Size(Ui.Label(row, label, 16), 0, 34, 1);
            return row;
        }

        private void UpdateHomePlacementStatus()
        {
            if (!EditingResidence || _homePlacementFinish == null) return;
            bool pending = _ctrl.PlaceId != null;
            bool picked = _ctrl.HasHomePlacementTarget;
            string issue = pending ? S.FurnitureEditBlocker(false) ?? _ctrl.PlaceError : null;
            bool canConfirm = picked && issue == null;
            _homePlacementFinish.interactable = !pending || canConfirm;
            if (_homePlacementStatus == null || _homePlacementConfirm == null) return;
            _homePlacementStatus.text = issue ?? (picked ? "可以放在这里" : "点击房间选择位置");
            _homePlacementStatus.color = issue != null ? Ui.Warn : picked ? Ui.Good : Ui.Dim;
            _homePlacementConfirm.interactable = canConfirm;
        }

        private RectTransform _placePanel, _shopPlacementContent;
        private Text _placeStatus;

        public void ShowPlacementPanel()
        {
            RefreshHomeDockVisibility();
            RefreshShopDockVisibility();
            if (EditingResidence)
            {
                if (_homePlacementPanel == null) BuildHomePlacementPanel();
                _homePlacementPanel.Anchor(1, 0, 1, 1, -HomeDockWidth, 70, 10, 80 + HudFunctionOffset);
                _homePlacementPanel.gameObject.SetActive(true);
                RefreshHomePlacementPanel();
                return;
            }
            if (_placePanel == null)
            {
                _placePanel = Ui.Panel(_dockCanvas.transform, "PlacePanel", Ui.PanelBg).rectTransform;
                _shopPlacementContent = Ui.Scroll(_placePanel);
                ((RectTransform)_shopPlacementContent.parent.parent).Anchor(0, 0, 1, 1, 10, 57, 6, 8);
                var finish = Ui.Button(_placePanel, "完成装修", _ctrl.EndPlacement, 17, Ui.ButtonHot);
                ((RectTransform)finish.transform).Anchor(0, 0, 1, 0, 10, 8, 10, -48);
            }
            _placePanel.Anchor(1, 0, 1, 1, -380, 70, 10, 80 + HudFunctionOffset);
            _placePanel.gameObject.SetActive(true);
            RefreshPlacementPanel();
        }

        public void HidePlacementPanel()
        {
            if (_placePanel != null) _placePanel.gameObject.SetActive(false);
            if (_homePlacementPanel != null) _homePlacementPanel.gameObject.SetActive(false);
            if (S == null) return;
            RefreshShopDockVisibility();
            RefreshHomeDockVisibility();
        }

        public void RefreshPlacementPanel()
        {
            if (EditingResidence) { RefreshHomePlacementPanel(); return; }
            if (!_ctrl.PlacingShop || _placePanel == null || !_placePanel.gameObject.activeSelf) return;
            var content = _shopPlacementContent;
            var scroll = content.parent.parent.GetComponent<ScrollRect>();
            float previousScroll = scroll.verticalNormalizedPosition;
            Ui.Clear(content);
            Text title = Ui.Label(content, "店铺装修（今天歇业）", 22, TextAnchor.MiddleLeft, Ui.Accent);
            Ui.Size(title, -1, 34);
            Text mode = Ui.Label(content, "俯视图 · 格线 1 米 · 吸附 0.25 米", 15, TextAnchor.MiddleLeft, Ui.Dim);
            Ui.Size(mode, -1, 24);
            Text help = Ui.Label(content, "左键放置或挪动 · R 旋转 · Esc 放回\nX 收纳 · 滚轮缩放 · Q/E 转视角 · V 复位", 15, TextAnchor.UpperLeft, Ui.Dim);
            Ui.Size(help, -1, 44);
            _placeStatus = Ui.Label(content, "", 16, TextAnchor.UpperLeft);
            Ui.Size(_placeStatus, -1, 56);

            Line(content, "待摆放的家具（店铺后仓与临时存放）", 17);
            string limit = S.CurrentShop.RetailKind == "restaurant"
                ? $"餐桌 {GameSession.RestaurantTablesPlaced(S.CurrentShop)} / {GameSession.RestaurantTableLimit(S.PlayerShop.Size)}"
                : $"货架 {S.PlacedFixtures(FixtureKind.Shelf)} / {S.ShopShelfLimit}";
            Line(content, limit, 17, Ui.Accent);
            bool any = false;
            foreach (var kv in S.FurnitureToPlaceList(true))
            {
                FurnitureDef def = FurnitureCatalog.Get(kv.Key);
                if (def == null) continue;
                any = true;
                string id = def.Id;
                var button = Ui.Size(Ui.Button(content, $"{def.Name} ×{kv.Value}", () => _ctrl.SelectStock(id), 17,
                    Ui.SelectedButton(_ctrl.PlaceId == id && !_ctrl.PlaceHoldsPlaced)), -1, 40);
                ItemButtonPortrait(button, "furn:" + id, 32);
            }
            if (!any) Ui.Size(Ui.Label(content, "暂无可摆放家具", 15, TextAnchor.MiddleLeft, Ui.Dim), -1, 30);

            if (_ctrl.PlaceId != null)
            {
                Ui.Size(Ui.Button(content, "旋转（R）", _ctrl.RotateGhost, 17), -1, 40);
                if (_ctrl.PlaceHoldsPlaced) Ui.Size(Ui.Button(content, "收进后仓（X）", _ctrl.StoreSelected, 17, Ui.ButtonSecondary), -1, 40);
            }
            var history = Ui.Row(content, 36);
            Ui.Size(Ui.Button(history, "撤销 Ctrl+Z", () => _ctrl.UndoPlacement(), 15, Ui.ButtonBg, S.CanUndoLayout), 0, 36, 1);
            Ui.Size(Ui.Button(history, "重做 Ctrl+Y", () => _ctrl.UndoPlacement(true), 15, Ui.ButtonBg, S.CanRedoLayout), 0, 36, 1);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = previousScroll;
        }

        private void UpdatePlacementStatus()
        {
            UpdateHomePlacementStatus();
            if (_placePanel == null || !_placePanel.gameObject.activeSelf || _placeStatus == null) return;
            if (!_ctrl.PlacingShop) return;
            if (_ctrl.PlaceId == null) _placeStatus.text = "选择待摆放的家具，或点击店里的家具移动。";
            else if (_ctrl.PlaceError == null) _placeStatus.text = "<color=#386047>这里可以放，点左键。</color>";
            else _placeStatus.text = "<color=#9C4634>" + _ctrl.PlaceError + "</color>";
        }

        // ---------- 头顶的“可以交互”提示 ----------

        private RectTransform _interactBox;
        private RectTransform _interactArrow;
        private Text _interactText;

        private void UpdateInteractMarker()
        {
            if (_interactBox == null)
            {
                Image bg = Ui.Panel(_labelCanvas.transform, "InteractLabel", Ui.Chrome);
                bg.raycastTarget = false;
                _interactBox = bg.rectTransform;
                _interactBox.anchorMin = _interactBox.anchorMax = Vector2.zero;
                _interactBox.pivot = new Vector2(0.5f, 0);
                _interactBox.sizeDelta = new Vector2(300, 40);
                _interactText = Ui.Label(bg.transform, "", 19, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f));
                _interactText.raycastTarget = false;
                _interactText.rectTransform.Anchor(0, 0, 1, 1, 14, 13, 14, 8);

                Text arrow = Ui.Label(_labelCanvas.transform, "▼", 34, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.2f));
                arrow.raycastTarget = false;
                _interactArrow = arrow.rectTransform;
                _interactArrow.anchorMin = _interactArrow.anchorMax = Vector2.zero;
                _interactArrow.pivot = new Vector2(0.5f, 0);
                _interactArrow.sizeDelta = new Vector2(44, 40);
            }

            bool show = _ctrl.TryGetInteract(out Vector3 world, out string label);
            Vector3 sp = _ctrl.Cam.WorldToScreenPoint(world);
            show &= sp.z > 0;
            _interactBox.gameObject.SetActive(show);
            _interactArrow.gameObject.SetActive(show);
            if (!show) return;
            string caption = "[F]  " + label;
            if (_interactText.text != caption)
            {
                _interactText.text = caption;
                float width = Mathf.Clamp(_interactText.preferredWidth + 54, 180, 580);
                _interactBox.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                _interactBox.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(52, _interactText.preferredHeight + 28));
            }
            var canvasRt = (RectTransform)_labelCanvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, LabelCam, out Vector2 local);
            Vector2 basePos = local + canvasRt.rect.size * 0.5f;
            float bob = Mathf.Sin(_uiTime * 5f) * 6f;
            _interactArrow.anchoredPosition = basePos + new Vector2(0, bob);
            Vector2 labelPos = basePos + new Vector2(0, 38 + bob);
            if (_ctrl.InInterior)
            {
                var size = _interactBox.rect.size;
                var area = new Rect(labelPos.x - size.x * .5f, basePos.y - 6, size.x, size.y + 50);
                float top = area.yMax;
                foreach (var bubble in _bubbleBounds)
                    if (bubble.visible && area.Overlaps(bubble.rect)) top = Mathf.Max(top, bubble.rect.yMax + 8 + size.y);
                foreach (var name in _emoteLabels)
                {
                    if (!name.gameObject.activeSelf) continue;
                    var pos = name.rectTransform.anchoredPosition;
                    if (area.Overlaps(new Rect(pos.x - name.preferredWidth * .5f, pos.y, name.preferredWidth, 28)))
                        top = Mathf.Max(top, pos.y + 35 + size.y);
                }
                if (top > area.yMax)
                {
                    labelPos.y = top - size.y;
                    _interactArrow.gameObject.SetActive(false);
                }
            }
            _interactBox.anchoredPosition = labelPos;
        }
    }
}
