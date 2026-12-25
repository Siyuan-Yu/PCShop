using System;
using System.Linq;
using System.Collections.Generic;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed class Employee
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string PersonId;
        public long CandidateLeavesAt;
        public string TransferShopId;
        public int TransferDay = -1;
        public int TransferRole = -1;
        public int AssemblyMinutes = 90, PurchaseMinutes = 2;
        public int Charm = -1;
        public int Intelligence = 50;
        public int Dexterity = 50, Stamina = 50;
        public EmployeePurchasePlan PurchasePlan = new EmployeePurchasePlan();
        public string LastPurchaseNote;
        public string Name;
        public long DailyWageYuan;

        /// <summary>旧档的个人收银耗时，保留用于存档兼容。</summary>
        public int CheckoutMinutes;

        public string Description;
        public int ShiftStart = 9 * 60, ShiftEnd = 21 * 60;
        public EmployeeSchedule Schedule = new EmployeeSchedule();
        public EmployeeWellbeing Wellbeing;
        public int BuildsCompleted;
        public bool OnDuty(GameTimestamp t) => TryShift(t.TotalMinutes, out _, out _);
        public bool TryShift(long at, out long start, out long end)
        {
            if(Wellbeing?.OnLeave(at)==true){start=end=-1;return false;}
            if(Schedule!=null && at>=Schedule.ActiveStart && at<Schedule.ActiveEnd) {start=Schedule.ActiveStart;end=Schedule.ActiveEnd;return true;}
            int a=Schedule!=null&&Schedule.PendingAt>=0&&at>=Schedule.PendingAt?Schedule.PendingStart:ShiftStart;
            int b=Schedule!=null&&Schedule.PendingAt>=0&&at>=Schedule.PendingAt?Schedule.PendingEnd:ShiftEnd;
            start=at/1440*1440+a;if(start>at)start-=1440;
            end=start+GameSession.ShiftMinutes(a,b);
            return at>=start&&at<end&&(Schedule==null||start>=Schedule.NextNotBefore);
        }

        public Money DailyWage => Money.FromYuan(DailyWageYuan);
    }

    public sealed partial class GameSession
    {
        public const int CandidateMinute = 9 * 60;
        public const int CandidatesPerNotice = 4;
        private const double RecruitmentSpecialistChance = 0.08;
        public static readonly Money RecruitmentNoticeFee = Money.FromYuan(50);
        public const int DutyStartMinute = 9 * 60;
        public const int DutyEndMinute = 21 * 60;

        private static readonly string[] Surnames = { "王", "李", "张", "刘", "陈", "杨", "赵", "黄", "周", "吴" };
        private static readonly string[] GivenNames = { "明远", "红梅", "志强", "玉珍", "建国", "晓燕", "大伟", "婷婷", "浩然", "丽丽" };

        private static string FormalEmployeeName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length != 3 || !Surnames.Contains(name.Substring(0, 1))) return name;
            string given = name.Substring(1);
            string formal = given == "小明" ? "明远" : given == "小红" ? "红梅" : given == "阿强" ? "志强" : given == "阿珍" ? "玉珍" : given;
            return name.Substring(0, 1) + formal;
        }

        private readonly List<Employee> _candidates = new List<Employee>();

        /// <summary>当前这家店的收银员 / 装机员（每家店各雇各的）。</summary>
        public Employee Employee
        {
            get => _focus.Employee;
            private set => _focus.Employee = value;
        }

        public Employee Assembler
        {
            get => _focus.Assembler;
            private set => _focus.Assembler = value;
        }
        public Employee Salesperson => _focus.Salesperson;
        public bool EverHired { get; private set; }
        public IReadOnlyList<Employee> Candidates => _candidates;

        private long _recruitmentArrivalAt;
        private string _recruitmentShopId;
        public Place RecruitmentInterviewPlace => City.HasPlace(_recruitmentShopId) ? City.GetPlace(_recruitmentShopId) : null;
        public bool AtRecruitmentInterview => InPlayerShop
            && (RecruitmentInterviewPlace == null || CurrentPlace == RecruitmentInterviewPlace);

        public const int CandidateLeaveMinute = 18 * 60;
        public string RecruitmentHoursText => $"贴告示后，{CandidatesPerNotice} 位应聘者次日 {Hm(CandidateMinute)} 到店，{Hm(CandidateLeaveMinute)} 离开。";
        public bool RecruitmentNoticePosted => _recruitmentArrivalAt > 0;
        public bool RecruitmentNeedsAttentionHere => AtRecruitmentInterview
            && (_candidates.Any(CandidateAvailable) || RecruitmentNoticePosted
                && new GameTimestamp(_recruitmentArrivalAt).Date == Clock.Today
                && Clock.MinuteOfDay < CandidateLeaveMinute);
        public string NextCandidateArrivalText => RecruitmentNoticePosted
            ? $"{DescribeDay(new GameTimestamp(_recruitmentArrivalAt).Date.TotalDays)} {Hm(CandidateMinute)}" : null;
        public bool CanAffordRecruitmentNotice(OwnedShop shop) => ShopAvailableCash(shop) >= RecruitmentNoticeFee;
        public bool CanPostRecruitmentNotice => CanScheduleRecruitmentNotice && CanAffordRecruitmentNotice(CurrentShop);
        private bool CanScheduleRecruitmentNotice => InPlayerShop && !IsGameOver && !RecruitmentNoticePosted
            && (RecruitmentInterviewPlace == null || !_candidates.Any(CandidateAvailable))
            && (!FirstRecruitmentNotScheduled || (StreetOpening && QuestCompleted("sale")) || OpeningStaffStep == OpeningStaffLesson.PostRecruitment);

        public bool PostRecruitmentNotice()
        {
            if (!CanScheduleRecruitmentNotice) return false;
            if (!Ledger.TryDebit(Clock.Today, "招聘", RecruitmentNoticeFee, "贴招聘告示",
                LedgerAttribution.ForShop(CurrentShop.Place.Id, transactionKind: "招聘")))
                return Fail($"现金不足，贴招聘告示需要 {RecruitmentNoticeFee}。");
            _recruitmentArrivalAt = GameTimestamp.From(Clock.Today.AddDays(1), CandidateMinute).TotalMinutes;
            _recruitmentShopId = null;
            if (FirstRecruitmentNotScheduled) _openingStaffWaitUntil = _recruitmentArrivalAt;
            return true;
        }

        public bool CandidateAvailable(Employee person) => person != null && _candidates.Contains(person)
            && person.CandidateLeavesAt > Clock.Now.TotalMinutes;
        public string CandidateWaitText(Employee person)
        {
            long left = Math.Max(0, person.CandidateLeavesAt - Clock.Now.TotalMinutes);
            return $"{DescribeDay((int)(person.CandidateLeavesAt / 1440))} {Hm((int)(person.CandidateLeavesAt % 1440))} 离开 · 还等 {left / 60} 小时 {left % 60} 分钟";
        }
        private void ExpireCandidates(bool clearAll = false)
        {
            for (int i = _candidates.Count - 1; i >= 0; i--)
            {
                var person = _candidates[i];
                if (!clearAll && person.CandidateLeavesAt > Clock.Now.TotalMinutes) continue;
                _candidates.RemoveAt(i);
                if (!_cityEmployeeAliases.TryGetValue(person.Id, out string id) || Flags.Contains(MetFlag(id))) continue;
                if (CityLifeCatalog.Person(id) == null)
                {
                    _cityPeople.Remove(id);
                    _cityExtraDefinitions.Remove(id);
                }
                _cityEmployeeAliases.Remove(person.Id);
            }
        }

        // ---------- 店里 ----------

        /// <summary>给排队的顾客结账，并推进结账耗时（太累会慢一点）。</summary>
        public bool Checkout(int customerId)
        {
            if (!InPlayerShop) return false;
            int minutes = PlayerShop.Checkout(customerId);
            if (minutes < 0) return false;
            AdvanceClock(minutes + (Player.Tired ? 1 : 0));
            return true;
        }

        public void SetMarkup(double markup)
        {
            if(ShopAuthorityBlocker(_focus) is string authority){Fail(authority);return;}
            double previous = PlayerShop.Markup;
            PlayerShop.Markup = markup;
            if (PlayerShop.Markup != previous) RecordConfirmedShopPricing();
        }

        public void ConfirmGoodsSalePrice(string id, long yuan)
        {
            if(ShopAuthorityBlocker(_focus) is string authority){Fail(authority);return;}
            if (PlayerShop.GoodsPriceOf(id).Yuan != yuan && PlayerShop.SetGoodsSalePrice(id, yuan))
                RecordConfirmedShopPricing();
        }

        public void ConfirmPartSalePrice(PartDef part, long yuan)
        {
            if(ShopAuthorityBlocker(_focus) is string authority){Fail(authority);return;}
            if (part != null && PlayerShop.PriceOf(part).Yuan != yuan && PlayerShop.SetPartSalePrice(part, yuan))
                RecordConfirmedShopPricing();
        }

        /// <summary>装机小游戏完成后交付：耗时随失误增加，技术 +2。</summary>
        public bool CompleteBuild(int orderId, int mistakes)
        {
            if (!InPlayerShop) return false;
            var order = System.Linq.Enumerable.FirstOrDefault(PlayerShop.Orders, o => o.Id == orderId);
            if (order == null) return Fail("订单已取消或完成。");
            int minutes = Math.Max(20, 60 - Player.Skill / 3 + Math.Max(order.Mistakes, Math.Max(0, mistakes)) * 5 + (Player.Tired ? 15 : 0));
            if (Clock.Now.MinutesUntil(order.DueAt) <= minutes) return Fail($"来不及交付：装机需要 {minutes} 分钟，已超过剩余交期。");
            if (order.EmployeeMinutesLeft > 0) return Fail("店员正在装这台机器，请等他完成。");
            if (!PlayerShop.ReserveBuild(orderId)) return Fail("配件不齐，装不了。");
            _manualBuildId = orderId;
            try { AdvanceClock(minutes); } finally { _manualBuildId = -1; }
            if (IsGameOver || !InPlayerShop || !PlayerShop.CompleteBuild(orderId)) return Fail("装机未交付，请检查订单状态。");
            Player.Skill = Math.Min(100, Player.Skill + 2);
            Say($"整机交付！用时 {minutes} 分钟。" + (order.ReputationReward > 0 ? $"名望 +{order.ReputationReward:0.#}。" : ""));
            return true;
        }

        /// <summary>用库存配件装一台整机摆上展示台：顾客能直接买走，也能吸引更多装机客。</summary>
        public bool AssembleDisplayPc(int tier)
        {
            if (!InPlayerShop) return Fail("得在店里才能装。");
            if (PlayerShop.DisplayPcs.Count >= PlayerShop.DisplaySlots) return Fail($"展示台摆满了（{PlayerShop.DisplaySlots} 台）。");
            if(_focus.PendingDisplayTier>=0&&_focus.PendingDisplayTier!=tier)return Fail("请先完成已保留进度的展示整机。");
            if(_focus.PendingDisplayTier<0)
            {
                if(PartCatalog.BuildList(tier).Any(p=>PlayerShop.Stock.CountAll(p)==0))return Fail("配件不齐，装不了。");
                foreach(var part in PartCatalog.BuildList(tier))PlayerShop.Stock.TakeOne(part);
                _focus.PendingDisplayTier=tier;_focus.PendingDisplayMinutes=Math.Max(20,60-Player.Skill/3+(Player.Tired?15:0));
            }
            var shop=_focus;int minutes=shop.PendingDisplayMinutes;
            int interruption=_bodyInterruptVersion;
            _manualDisplayShop=shop;try{AdvanceClock(minutes);}finally{_manualDisplayShop=null;}
            if(interruption!=_bodyInterruptVersion||!InPlayerShop)return Fail("身体不适，装机暂停；配件和剩余进度已保留，回店后可继续。");
            if(shop.PendingDisplayMinutes>0)return false;
            shop.Sim.RestoreDisplay(shop.Sim.DisplayPcs.Concat(new[]{tier}).ToArray());shop.PendingDisplayTier=-1;
            Player.Skill = Math.Min(100, Player.Skill + 1);
            Say($"装好一台{PartCatalog.TierName(tier)}整机摆上展示台，用时 {minutes} 分钟。");
            return true;
        }

        /// <summary>把展示台上的一台拆回散件。</summary>
        public bool DisassembleDisplayPc(int tier)
        {
            if (!InPlayerShop) return Fail("得在店里才能拆。");
            if (!PlayerShop.DisassembleDisplay(tier)) return Fail("展示台上没有这一档的整机。");
            AdvanceClock(15);
            Say($"把{PartCatalog.TierName(tier)}整机拆回了散件。");
            return true;
        }

        /// <summary>装机报价（市场价合计 + 手工费），用于界面显示配件需求。</summary>
        public List<PartDef> MissingParts(BuildOrder order) => PlayerShop.MissingParts(order);

        // ---------- 招人 ----------

        public bool Hire(int candidateIndex)
        {
            if (IsGameOver || candidateIndex < 0 || candidateIndex >= _candidates.Count) return false;
            if (RecruitmentInterviewPlace != null && !AtRecruitmentInterview) return Fail("请到核准招聘的门店面试。");
            string capacity=StaffCapacityBlocker(_focus);if(capacity!=null)return Fail(capacity);
            if (!CandidateAvailable(_candidates[candidateIndex])) return Fail("这位应聘者已经离开了。");
            var hired=_candidates[candidateIndex];AddShopEmployee(_focus,EmployeeRole.Cashier,hired);_employeeHireShops[hired.Id]=_focus.Place.Id;
            EverHired = true;
            AudioCue?.Invoke(SessionAudioCue.Hire);
            _candidates.RemoveAt(candidateIndex);
            Show("雇到人了",IsDedicatedVenue(PlayerShopPlace)?$"{hired.Name}受聘为场馆值守员，默认每天 9:00–21:00，日薪 {hired.DailyWage}，按实际排班与到岗结算。可在员工管理调整班次。":$"{hired.Name} 每天 9:00–21:00 在本店收银（可在员工管理重新安排岗位），日薪 {hired.DailyWage}，每天结算。\n他在班就持续收银，你在店内装机或外出都不影响。");
            return true;
        }

        public void FireAssembler()
        {
            if (Assembler == null) return;
            Say(Assembler.Name + "离职了。"); RemoveShopEmployee(_focus,EmployeeRole.Assembler,Assembler);
        }
        public void CycleShift(bool assembly)
        {
            var e = assembly ? Assembler : Employee;
            if (e == null) return;
            SetEmployeeShift(e.Id, e.ShiftStart==540&&e.ShiftEnd==1020?780:540, e.ShiftStart==540&&e.ShiftEnd==1260?1020:1260);
        }

        public void Fire()
        {
            if (Employee == null) return;
            Say($"{Employee.Name} 走了。");
            RemoveShopEmployee(_focus,EmployeeRole.Cashier,Employee);
        }

        public bool IsEmployeeOnDuty(GameTimestamp t)
        {
            return Employees.Where(e=>e.Shop==_focus&&(e.Role==EmployeeRole.Cashier||e.Role==EmployeeRole.Assembler||IsSpecialBusiness(_focus)&&(e.Role==EmployeeRole.Chef||e.Role==EmployeeRole.Waiter||e.Role==EmployeeRole.Appraiser||e.Role==EmployeeRole.Repairer))).Any(e=>e.Person.OnDuty(t));
        }

        public (bool WillClose, string Message) ShopLeaveStatus()
        {
            var shop = CurrentShop;
            bool venue = IsDedicatedVenue(shop.Place);
            if (!(venue ? VenueOpen(shop.Place) : shop.Sim.IsOpen))
                return (false, "当前未营业");

            var now = Clock.Now;
            bool special = IsSpecialBusiness(shop);
            bool staysOpen = venue ? VenueOpen(shop.Place, false)
                : special ? SpecialOpen(shop, now, false) : shop.Sim.IsOpenAt(now, false);
            if (shop.RetailKind == "restaurant")
            {
                if (!staysOpen) return (true, "没有在岗的餐馆员工，离开后关门");
                if (SpecialWorkers(shop, EmployeeRole.Chef, now).Length == 0)
                    return (false, "缺厨师，离店后新单没人做，客人可能等走");
                return SpecialWorkers(shop, EmployeeRole.Waiter, now).Length > 0
                    ? (false, "服务员在岗，离开后会继续上菜、收桌和收款")
                    : (false, "餐馆继续营业，暂无在岗服务员上菜和收款");
            }
            if (!staysOpen)
                return (true, venue ? "当前没有在岗值守员，离开后关门" : "当前没有在岗收银员，离开后关门");

            if (!venue && InPlayerShop && shop.RetailKind == "computer" && shop.Sim.Queue.Count == 0
                && OnDisplayCount == 0 && ShopStaff(shop, EmployeeRole.Cashier).Any(e => CityEmployeeAvailable(e, shop)))
                return (false, "有收银员在岗，货架空了，补货后才能卖");
            if (ShopStaff(shop, EmployeeRole.Cashier).Any(e => CityEmployeeAvailable(e, shop)))
                return (false, venue ? "有值守员在岗，离开后继续营业" : "有收银员在岗，离开后继续营业");
            if (special)
                return (false, "无在岗收银员，收购师继续收购");
            return (false, "无在岗收银员，装机员代收银，离开后继续营业");
        }

        private void RefreshRecruitmentCandidates()
        {
            if (!RecruitmentNoticePosted || Clock.Now.TotalMinutes < _recruitmentArrivalAt) return;
            long leaveAt = _recruitmentArrivalAt + CandidateLeaveMinute - CandidateMinute;
            _recruitmentArrivalAt = 0;
            if (RecruitmentInterviewPlace is Place target
                && (ShopAt(target.Id) is not OwnedShop hiringShop || !hiringShop.Rented || !PlayerManagesShop(hiringShop)))
            {
                _recruitmentShopId = null;
                Say("招聘门店已不可经营，本批招聘已取消。");
                return;
            }
            if (Clock.Now.TotalMinutes >= leaveAt || IsGameOver || MyShopCount == 0) return;

            // 取三个分数的平均值，让大多数应聘者的能力集中在中段。
            int RollAttribute() => (Random.Next(15, 90) + Random.Next(15, 90) + Random.Next(15, 90)) / 3;
            int firstNewCandidate = _candidates.Count;
            for (int i = 0; i < CandidatesPerNotice; i++)
            {
                bool higherWage = Random.Chance(0.5);
                var e = new Employee
                {
                    CandidateLeavesAt = leaveAt,
                    Name = Surnames[Random.Next(0, Surnames.Length)] + GivenNames[Random.Next(0, GivenNames.Length)],
                    Charm = RollAttribute(),
                    Intelligence = RollAttribute(),
                    AssemblyMinutes = Random.Next(70, 131),
                    PurchaseMinutes = Random.Next(2, 7),
                    DailyWageYuan = higherWage ? Random.Next(150, 181) : Random.Next(100, 131),
                    Dexterity = RollAttribute(),
                    Stamina = RollAttribute(),
                };
                e.Description = higherWage ? "有门店工作经验，也愿意学习其他岗位" : "踏实肯干，做事比较仔细";
                BindCityCandidate(e);
                _candidates.Add(e);
            }

            if (!Random.Chance(RecruitmentSpecialistChance)) return;
            var generated = _candidates.Skip(firstNewCandidate)
                .Where(candidate => CityLifeCatalog.Person(candidate.PersonId) == null).ToArray();
            if (generated.Length == 0) return;

            var specialist = Random.Pick(generated);
            int score = Random.Next(90, 96);
            switch (Random.Next(0, 4))
            {
                case 0: specialist.Intelligence = score; break;
                case 1: specialist.Charm = score; break;
                case 2: specialist.Dexterity = score; break;
                case 3: specialist.Stamina = score; break;
            }
        }

        private void PayWages(GameDate day)
        {
            PayEmployeeWorkday(day);
        }
    }
}
