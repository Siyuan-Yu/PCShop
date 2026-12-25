using System;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // A completed outing moves only this pair's routine forward, never a menu preview.
        public enum TablePlay { PassDish, Pour, Snapshot, Toast, Hotpot }
        public readonly struct TablePlan
        {
            public readonly TablePlay Game;
            public readonly OutingRule Rule;
            public readonly int Dish;
            public readonly float Fill;
            public readonly string Ask, Reply, Memory;
            internal TablePlan(TablePlay game, int dish, float fill, string ask, string reply, string memory, OutingRule rule = OutingRule.Classic)
            {
                Rule = rule;
                Game = game; Dish = dish; Fill = fill; Ask = ask; Reply = reply; Memory = memory;
            }
        }

        // Which little habit comes first, and what they notice when someone remembers it.
        private static (int dish, int first, string reply) TableHabit(string id) => id switch
        {
            "life_ming" => (1,0,"两手都是机油那阵，师傅也总替我挪盘子。"),
            "life_singer" => (2,1,"刚好够润润嗓子。开唱前我就爱喝这么多。"),
            "lin" => (0,0,"还跟小时候一样，先盛饭，再慢慢挑菜。"),
            "res_coder" => (2,1,"这回我先把电脑包挪开了，放心倒。"),
            "keeper_phone" => (1,2,"正好拿这张给客人看，新换的镜头真清楚。"),
            "keeper_agent" => (0,1,"带人看了一下午的房，终于能坐下喝口热的。"),
            "res_student" => (1,3,"敬明天不用赶早课！"),
            "momo" => (2,2,"这张拿来做开头，下一张就拍空盘子。"),
            "ake" => (1,3,"这次不用看镜头，碰一个！"),
            "qiao" => (0,2,"光落在碗沿上，比我用补光灯拍得还好。"),
            "life_ning" => (0,0,"谢谢。我一边背书一边吃饭，总忘了吃这一碗。"),
            "life_creator" => (2,2,"我要照着这个做一套小小的餐具。"),
            "life_coach" => (1,0,"训练完就惦记着这一口。"),
            "life_golfer" => (0,3,"今天不计杆，碰一个就好。"),
            "life_curator" => (2,2,"这张就叫《开饭前的三秒钟》。"),
            "life_designer" => (2,0,"长袖子够不着，还是你想到啦。"),
            "resident_dengyue" => (1,2,"这光线，正好拿来画店门口的招牌。"),
            "resident_baiming" => (1,0,"留个位置，我回去照着这桌做个模型。"),
            "resident_zhaoyu" => (0,3,"听，杯口碰出来的声音，真脆。"),
            "resident_jiyun" => (2,0,"今天也有人给我布菜了。"),
            "resident_luoya" => (1,1,"散场后喝一口热的，嗓子最舒服。"),
            "resident_ningxi" => (1,2,"这次照片里终于没有我的相机带了。"),
            "resident_zengyu" => (2,1,"平常都是我给客人续杯，今天轮到我了。"),
            "racer_0" => (0,3,"就这么说定了，今天谁也不抢跑。"),
            "racer_3" => (1,1,"修了一下午车，最想喝的就是这口。"),
            "res_grandpa" => (2,0,"这道软和，正合我的口。"),
            "landlady" => (0,1,"这杯茶的颜色跟我家窗台那盆月季一样。"),
            _ => (ConversationSeed(id) % 3, ConversationSeed(id) % 4, null)
        };

        public string TablePartner(CityActivity a)
        {
            if (!IsRestaurantMeal(a) || IsAutomaticMeal(a)) return null;
            var def = CityActivityService(a);
            if ((def?.LogicalId ?? def?.Id) is not ("dinner" or "hotpot" or "snack")) return null;
            return a.Participants.FirstOrDefault(p => p.Phase == CityParticipantPhase.Participating)?.PersonId;
        }

        public TablePlan NextTable(string id, string meal, int choice = 0)
        {
            var f = FriendOf(id);
            if (meal == "dinner" && PlannedScene(id) is { Game: "dinner" } scene)
                return new TablePlan(scene.Table, scene.Dish, .5f, scene.Prompt, scene.Reaction, scene.Label);
            if (meal == "dinner" && NewPlan(id)?.Table is TablePlan personal) return personal;
            if (meal == "dinner" && PersonalStop(id,meal)?.Table is TablePlan favorite) return favorite;
            var habit = TableHabit(id);
            int visit = f?.TableVisits ?? 0;
            if (meal == "dinner" && visit % 3 == 1 && MonthlyLife.TryGetValue(id, out var habits))
                foreach (var outing in habits)
                    if (outing.Specialty.Play == ParkPlay.None && outing.Table is TablePlan table && (int)table.Game + 1 != f.LastTablePlay)
                    {
                        string memory = table.Rule switch
                        {
                            OutingRule.TeaForTwo => "分了两杯深浅不同的茶",
                            OutingRule.MenuPhotos => "给主菜和豆腐各拍了一张照片",
                            _ => "跟着节奏碰了两次杯"
                        };
                        return new TablePlan(table.Game, table.Dish, table.Fill, table.Ask, table.Reply,
                            $"和{CityPerson(id).Name}一起{memory}", table.Rule);
                    }
            int seed = ConversationSeed(id);
            bool pot = meal == "hotpot";
            var game = (TablePlay)((habit.first + visit) % 4);
            if (pot)
            {
                // Don't slide a boiling pot across the table.
                game = ((f?.PotVisits ?? 0) % 4) switch
                {
                    0 => TablePlay.Hotpot, 1 => TablePlay.Pour, 2 => TablePlay.Snapshot, _ => TablePlay.Toast
                };
            }
            if ((f?.LastTablePlay ?? 0) == (int)game + 1)
                game = (TablePlay)(((int)game + 1) % 4);
            int dish = game == TablePlay.Snapshot ? 1 : (habit.dish + visit / 4) % 3;
            if (pot && game == TablePlay.PassDish) dish = 2;
            string main = pot ? "火锅" : meal == "snack" ? choice == 0 ? "汤面" : "小菜" : choice == 0 ? "家常菜" : "炖菜";
            string item = dish == 0 ? "米饭" : dish == 1 ? main : "豆腐";
            string name = CityPerson(id)?.Name;
            string reply = visit == 0 && !pot ? habit.reply : null;
            float fill = .5f + ((seed + visit / 4) % 3) * .10f;
            string amount = fill < .55f ? "半杯" : fill < .65f ? "六分满" : "七分满";
            string toast = f?.LastTablePlay switch
            {
                (int)TablePlay.Snapshot + 1 => "上回那张照片我还留着。敬摄影师！",
                (int)TablePlay.Pour + 1 => "上回你帮我添的茶。今天拿茶碰个杯！",
                _ => f?.ParkVisits > 0 ? "以茶代酒，敬上次一起散步！" : "来，为今天能一起吃饭碰个杯！"
            };
            return game switch
            {
                TablePlay.Pour => new(game, dish, fill, $"帮我添茶，{amount}就好。", reply ?? "正好，一会儿我给你添。",
                    $"给{name}续了{amount}热茶"),
                TablePlay.Snapshot => new(game, dish, 0, $"开吃前，给这{(pot ? "锅" : "份")}{item}拍张照吧。", reply ?? "连热气都拍进去了，趁热吃吧。",
                    $"和{name}拍下了刚上桌的{item}"),
                TablePlay.Toast => new(game, dish, 0, toast,
                    reply ?? "叮！这一声刚刚好。", $"和{name}吃{main}时碰了杯茶"),
                TablePlay.Hotpot => new(game, 1, .6f, "豆腐浮起来的时候，帮我捞一块！", "还冒着热气，先晾一会儿。", $"涮火锅时给{name}捞了一块嫩豆腐"),
                _ => new(game, dish, 0, $"把{item}往我这边挪一点，好吗？", reply ?? "够得着了！留一半给你。", $"吃饭时把{item}递到了{name}手边")
            };
        }

        public bool FinishTablePlay(CityActivity a, string id)
        {
            if (a == null || a.TablePlayed || id == null || a != RunningCityActivity || IsGameOver
                || CurrentPlace?.Id != a.VenueId || TablePartner(a) != id) return false;
            a.TablePlayed = true;
            return true;
        }

        private void RememberMeal(CityActivity a, string id, string game, ref string memory, ref string follow)
        {
            var f = Friend(id);
            var plan = NextTable(id, game, a.ServiceChoice);
            f.TableVisits++;
            f.LastTablePlay = a.TablePlayed ? (int)plan.Game + 1 : 0;
            if (game == "hotpot") f.PotVisits++;
            if (a.TablePlayed)
            {
                memory = plan.Memory;
                if (game == "dinner" && NewPlan(id)?.Table != null)
                {
                    memory = $"和{CityPerson(id).Name}一起吃饭 · {plan.Memory}";
                    // 递菜、倒茶等动作完成时已当场回应，结算只保留新消息。
                }
                else if (game != "dinner" || PlannedScene(id)?.Game != "dinner") OutingLine(a, memory + "。");
            }
            follow = NextTable(id, game).Game switch
            {
                TablePlay.Pour => "下次吃饭，咱俩叫壶热茶吧。",
                TablePlay.Hotpot => "下次涮锅，帮我盯着豆腐好不好？",
                TablePlay.Snapshot => "下次开吃前，咱们拍张照吧？",
                TablePlay.Toast => "改天一起吃饭，拿茶碰个杯？",
                _ => "下次还坐一起，咱俩分着吃。"
            };
        }

        // Start with each resident's existing specialty. Rotate assistance, not song data or fish odds.
        public int DuetVisits(string id) => FriendOf(id)?.DuetVisits ?? 0;
        public string DockRole(string id)
        {
            string original = FishingRole(id);
            var f = FriendOf(id);
            if (f == null) return original;
            int first = original switch { "watch" => 0, "net" => 1, "reel" => 2, _ => 3 };
            return ((first + f.DockVisits) % 4) switch { 0 => "watch", 1 => "net", 2 => "reel", _ => "rival" };
        }
    }
}
