using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;

namespace PCShopSell.Core.Session
{
    public sealed class PersonCircleLink
    {
        public string PersonId, Name, Relationship;
    }

    public sealed class ConversationTrait
    {
        public string Name;
        public int Unlock;
        public bool Known;
    }

    public sealed partial class GameSession
    {
        public const int AskAboutOthersMinRelation = 30;
        private static readonly string[] CasualTopics = { "work", "interest", "life", "friends" };
        public IEnumerable<PersonCircleLink> PersonCircle(string speakerId, Func<string, FormattableString, string> render = null)
        {
            var links = CityLifeCatalog.Relations.Where(r => r.From == speakerId)
                .Select(r => new PersonCircleLink { PersonId = r.To, Relationship = PresentText(render, r.Kind) }).ToList();
            if (ChapterNeighbor(speakerId) is string neighbor)
                links.Add(new PersonCircleLink { PersonId = neighbor, Relationship = FriendChapter.For(speakerId).Title });
            foreach (var friend in _friends.Values)
                if (friend.ChapterLaterDay > 0 && ChapterNeighbor(friend.Person) == speakerId)
                    links.Add(new PersonCircleLink { PersonId = friend.Person, Relationship = FriendChapter.For(friend.Person).Title });
            foreach (var activity in _cityActivities.Where(a => a.State == CityActivityPhase.Completed
                && a.Participants.Any(p => p.PersonId == speakerId)))
                foreach (var participant in activity.Participants.Where(p => p.PersonId != speakerId))
                    links.Add(new PersonCircleLink { PersonId = participant.PersonId,
                        Relationship = PresentText(render, (FormattableString)$"一起参加过{CityActivityService(activity)?.Name ?? "活动"}") });
            var worker = Employees.FirstOrDefault(e => e.Person.PersonId == speakerId);
            if (worker != null)
                foreach (var colleague in Employees.Where(e => e.Shop == worker.Shop && e.Person.PersonId != speakerId))
                    links.Add(new PersonCircleLink { PersonId = colleague.Person.PersonId, Relationship = PresentText(render, "同一家店工作的同事") });
            return links.Where(link => !string.IsNullOrEmpty(link.PersonId) && link.PersonId != speakerId && CityPerson(link.PersonId) != null
                && (link.PersonId!=CityLifeCatalog.InvitationTestPersonId || DebugInvitationPersonEnabled))
                .GroupBy(link => link.PersonId).Select(group => new PersonCircleLink {
                    PersonId = group.Key, Name = CityPerson(group.Key).Name,
                    Relationship = string.Join(PresentText(render, "；"), group.Select(link => link.Relationship).Distinct())
                }).OrderBy(link => link.Name).ToArray();
        }
        public string RemoteConversationBlocker(string id)
        {
            if(IsGameOver)return "现在不能交谈";
            if(!IsMet(id))return "先当面聊一聊，对方会自动加入通讯录";
            if(CityPerson(id)==null&&Npcs.Get(id)==null&&Rosters.Get(id)==null&&Residents.Get(id)==null)return "找不到这个联系人";
            return null;
        }
        public string AskAboutOthersBlocker(string speakerId, string targetId = null, bool remote = false)
        {
            if (IsGameOver) return "现在不能交谈";
            if(remote){var why=RemoteConversationBlocker(speakerId);if(why!=null)return why;}
            else if (!CitySamePlace(speakerId)) return "需要当面聊天";
            if (Relation(speakerId) < AskAboutOthersMinRelation) return "熟悉度 " + AskAboutOthersMinRelation + " 解锁";
            var circle = PersonCircle(speakerId).ToArray();
            if (targetId == null) return circle.Length == 0 ? "目前没有可以打听的熟人" : null;
            return circle.Any(link => link.PersonId == targetId) ? null : "对方不认识这个人，不能随便打听";
        }
        public string AskAboutPerson(string speakerId, string targetId, bool remote = false,
            Func<string, FormattableString, string> render = null)
        {
            string why = AskAboutOthersBlocker(speakerId, targetId, remote);
            if (why != null) return why;
            if (!GreetPerson(speakerId, remote)) return "现在无法和对方交谈。";
            var link = PersonCircle(speakerId).First(person => person.PersonId == targetId);
            var speaker = CityPersonState(speakerId); var target = CityPersonState(targetId);
            string name = CityPerson(speakerId)?.Name ?? "对方";
            var workplace = City.HasPlace(target?.WorkPlaceId) ? City.GetPlace(target.WorkPlaceId) : null;
            string role = CityPersonRole(targetId);
            FormattableString opening = $"{link.Name}啊，我认识。我们是{link.Relationship}。";
            FormattableString work = workplace == null ? (FormattableString)$"对方平时是{role}。"
                : $"对方在「{workplace.Name}」工作，做的是{role}。";
            string text = opening + "\n" + work;
            string display = text;
            if (render != null)
            {
                string relation = PersonCircle(speakerId, render).First(person => person.PersonId == targetId).Relationship;
                if (workplace != null) work = $"对方在「{ConversationPlaceName(workplace, render)}」工作，做的是{role}。";
                display = PresentText(render, (FormattableString)$"{link.Name}啊，我认识。我们是{relation}。") + "\n" + PresentText(render, work);
            }
            if (speaker != null) speaker.KnownRelations = (speaker.KnownRelations ?? Array.Empty<string>()).Union(new[] { targetId }).ToArray();
            Flags.Add("heard:" + targetId);
            if (target != null) target.KnownTopics = (target.KnownTopics ?? Array.Empty<string>()).Union(new[] { "work" }).ToArray();
            if (Relation(speakerId) >= 50 && ConversationTraits(targetId)[0].Name is string interest)
            {
                FormattableString hobby = $"对方平时喜欢{interest}，有机会你们可以自己聊聊。";
                text += "\n" + hobby;
                display += "\n" + PresentText(render, hobby);
                if (target != null) target.KnownTopics = target.KnownTopics.Union(new[] { "trait:0" }).ToArray();
            }
            string key = speakerId + ":about:" + targetId;
            bool fresh = !_cityTopicDay.TryGetValue(key, out int day) || day != Clock.Today.TotalDays;
            if (fresh)
            {
                _cityTopicDay[key] = Clock.Today.TotalDays;
                RememberSocial(speakerId, "向" + name + "打听了" + link.Name + "。\n" + text);
            }
            OnCityStoryTalk(speakerId, "friends");
            return display;
        }

        private string ConversationPlaceName(World.Place place, Func<string, FormattableString, string> render)
        {
            if (ShopAt(place.Id) is OwnedShop shop) return ShopTitle(shop, render);
            return place.Kind == World.PlaceKind.Home && place.DoorNumber > 0
                ? PresentText(render, (FormattableString)$"{City.StreetName(place.StreetId)} · {place.DoorNumber}号住宅")
                : PresentText(render, place.Name);
        }

        public IEnumerable<ContactInfo> SavedConversationContacts() => Contacts().Concat(_cityPeople.Values
            .Select(p => CityPerson(p.PersonId)).Where(p => p != null)
            .Select(p => new ContactInfo { Id = p.Id, Name = p.Name, Role = CityPersonRole(p.Id), Level = Relation(p.Id),
                Group = StaffWorkplace(p.Id) is World.Place work
                    ? work.Kind == World.PlaceKind.Wholesaler ? ContactGroup.Market : ContactGroup.Street
                    : ContactGroup.Neighbors }))
            .Where(p => IsMet(p.Id)).GroupBy(p => p.Id).Select(p => p.First());

        // Reading a profile never unlocks chapters or advances a relationship.
        public string[] LearnedPersonStories(string id)
        {
            var stories = new List<string>();
            stories.AddRange(SocialBatchLearnedStories(id));
            if (id == "story_shenxiao" && Flags.Contains("exhibit:shenxiao-details"))
                stories.Add("你和他的父亲一起看过城市模型。沈晓记得的是窗边的小凳子，普通现货不能冒充他记忆里的旧款。");
            if (id == "life_creator" && Flags.Contains("exhibit:luzhi-feedback"))
                stories.Add("你到陆栀的展位认真反馈过模型设计，她记下了实际观察到的细节。");
            if (id == "res_grandpa" && Flags.Contains("outdoor:grandpa-story"))
                stories.Add("周国良在钓台边聊起年轻时河边的日子。比起钓到什么，他更喜欢有人愿意坐下来听他说说话。");
            if (id == "resident_qiaosong" && Flags.Contains("fishing:qiaosong-story"))
                stories.Add("乔松聊起从忙碌园艺工作退休后的生活。如今他更愿意陪朋友在水边坐坐，不再以钓获多少衡量一天。");
            stories.AddRange(_brandStories.Where(s=>s.Stage==3 && s.PersonId==id && !string.IsNullOrWhiteSpace(s.Conclusion)).Select(s=>s.Conclusion));
            int heard = CityPersonState(id)?.StoryChapter ?? 0;
            var definition = CityPerson(id);
            if (definition?.Stories != null) stories.AddRange(definition.Stories.Take(Math.Max(0, heard)));
            var staffStories = Rosters.StoriesOf(id);
            if (staffStories != null) stories.AddRange(staffStories.Take(StaffStoriesHeard(id)));
            if (Npcs.Get(id) != null)
                for (int i = 0; i < Math.Min(NpcTalk.LifeChapterTotal, LifeChaptersHeard(id)); i++)
                    stories.Add(NpcTalk.LifeStory(id, i));
            return stories.Where(story => !string.IsNullOrWhiteSpace(story)).Distinct().ToArray();
        }

        public bool HasGreeted(string id) => IsMet(id) || Flags.Contains("greeted:" + id);
        public bool GreetPerson(string id, bool remote = false)
        {
            var person = CityPerson(id);
            if (IsGameOver || person == null && Npcs.Get(id) == null && Rosters.Get(id) == null && Residents.Get(id) == null) return false;
            if(remote){if(RemoteConversationBlocker(id)!=null)return false;}
            else if (CityPersonState(id) != null && !CitySamePlace(id)) return false;
            if (!IsMet(id))
            {
                if (!remote && IsGuest(RunningCityActivity, id))
                    SettleTableIntroduction(RunningCityActivity, greeting: true);
                Meet(id, 3);
                SayFormatted($"已将{person?.Name ?? Npcs.Get(id)?.Name ?? Rosters.Get(id)?.Name}存入通讯录。");
            }
            _lifeContact[id] = Clock.Now.TotalMinutes;
            if (!remote) CheckBarIntroduction(id);
            return true;
        }

        private static int ConversationSeed(string id)
        {
            int hash = 0;
            foreach (char c in id ?? "") hash = (hash * 31 + c) & 0x7fffffff;
            return hash;
        }
        public ConversationTrait[] ConversationTraits(string id)
        {
            var def = CityPerson(id);
            string interest = PersonalInterest(id) ?? def?.Interest ?? Npcs.Get(id)?.Likes ?? "";
            switch (interest)
            {
                case "dinner": interest = "美食"; break;
                case "football": interest = "足球"; break;
                case "ktv": interest = "唱歌"; break;
                case "fishing": interest = "钓鱼"; break;
                case "market": interest = "逛市场"; break;
                case "hike": interest = "徒步"; break;
            }
            string[] names = id == "res_cook" ? new[] { "抽烟", "骑车" }
                : new[] { string.IsNullOrWhiteSpace(interest) ? null : interest,
                    Npcs.All.Any(n => n.Id == id && !string.IsNullOrWhiteSpace(n.GiftName)) ? "喜欢的小礼物" : null };
            int first = id == "res_cook" || ConversationSeed(id) % 2 == 0 ? 0 : 15;
            var state = CityPersonState(id);
            return names.Select((name, i) => new ConversationTrait {
                Name = name, Unlock = i == 0 ? first : 30,
                Known = name != null && (Relation(id) >= (i == 0 ? first : 30)
                    || (state?.KnownTopics ?? Array.Empty<string>()).Contains("trait:" + i))
            }).ToArray();
        }
        public string ConversationTraitText(string id, int index)
        {
            var traits = ConversationTraits(id);
            if (index < 0 || index >= traits.Length || traits[index].Name == null) return "";
            if (!traits[index].Known) return "还不知道这一点。熟悉度达到 " + traits[index].Unlock + " 后逐渐了解。";
            if (id == "res_cook") return index == 0 ? "罗志勇闲下来时会抽烟。" : "罗志勇喜欢骑车，闲聊时常会提到路上的见闻。";
            return index == 0 ? traits[index].Name : "喜欢收到：" + Npcs.Get(id).GiftName + "。";
        }
        private static readonly IReadOnlyDictionary<string, string> CharacterIntroductions = new Dictionary<string, string>
        {
            ["res_student"] = "陆宇。哎，你这儿有能接老手柄的转接头吗？我找了三家，全卖给我同一种不对的。",
            ["life_ming"] = "叫我许明就行。你手里那件要修得让我先看看，我这儿螺丝最小的也有。",
            ["lin"] = "哎，认得我吧？你要装没认出，我就当着这条街把你小时候的事讲一遍。",
            ["life_singer"] = "我是温音。刚才……你站那儿多久了？我哼的不是店里在放的那首。",
            ["life_ning"] = "顾宁。你等我把这笔对上。三十八，三十九……好了，你刚才找我？",
            ["momo"] = "我是莫文宁，叫莫莫也行。你手里那东西能不能转一下？啊，顺嘴了，没开摄像头。",
            ["life_curator"] = "任帆。你要找展位，我抽屉里有图。只想闲逛，那张图就别急着拿。",
            ["life_creator"] = "陆栀。看归看，先别碰那只兔子。我昨天给它上了发条，今天还没敢松手。",
            ["life_designer"] = "我是温岚。先把衣服穿上，活动一下再照镜子。你要是抬不起胳膊，再好看我也不给你结账。",
            ["resident_zhaoyu"] = "赵予。你坐下说就行。我在听卷帘门，没录你。",
            ["resident_dengyue"] = "邓悦。我在画对面那块招牌。等一下——你看那第二个字，是斜着写的还是板子钉歪了？",
            ["resident_zengyu"] = "曾玉。先说你能不能吃酸。我这儿试出来的酸，和菜单上写的微酸不是一回事。",
            ["resident_jiyun"] = "季云。您请坐。茶刚沏，杯子烫。临时加人也先告诉我一声，我看看厨房能不能做。",
            ["keeper_agent"] = "我叫陈启明。来看铺？先说你做什么买卖。租金往后放，我先看有没有合适的门宽。",
            ["keeper_phone"] = "唐晓芸。手机摔哪边了？给我看。行，只坏个角，你可以先把那口气喘完。",
            ["life_coach"] = "郑禾。来打球先系鞋带。别光看我，我也刚绊了一下。",
            ["racer_0"] = "许星澜。想上场？先看弯前那块牌。忘了在那儿松油门，头盔再新也没用。",
            ["ake"] = "柯承安，你也可以喊阿柯。平时我会说欢迎进直播间。今天用不着，随便坐。",
            ["qiao"] = "乔雨桐。你问我挑哪款，得先说怎么用。等等，你是来问东西还是来找人聊天的？",
            ["resident_baiming"] = "我是白明。桌上那排楼是纸做的，你往左半步。对，右手边那栋已经倒过三回了。",
            ["resident_ningxi"] = "宁汐。你可以往前走，相机没开。我拍的是木头上这道磨痕。",
            ["res_coder"] = "陈志衡。你叫我是吧？刚下班，我听见有人喊还以为群里又报错。",
            ["life_golfer"] = "陶川。稍等。刚才叫了两声……没了。你说吧，我听着。",
            ["racer_3"] = "顾若宁。来看车先把维修册翻了，你要看漆我一会儿再开灯。",
            ["resident_luoya"] = "罗雅。你先找地方坐，我把这句唱完。到最后一拍的时候，麻烦你敲一下桌子。",
        };

        public string CasualConversation(string id, bool remote = false) => CasualConversation(id, remote, null);

        public string CasualConversation(string id, bool remote, Func<string, FormattableString, string> render)
        {
            string text = CasualConversation(id, remote, out var followUp, render);
            string story = followUp?.Invoke();
            if (string.IsNullOrEmpty(story)) return text;
            story = PresentText(render, story);
            return string.IsNullOrEmpty(text) ? story : PresentText(render, text) + "\n\n" + story;
        }

        public string CasualConversation(string id, bool remote, out Func<string> followUp,
            Func<string, FormattableString, string> render = null)
            => CasualConversation(id, remote, out followUp, out _, render);

        public string CasualConversation(string id, bool remote, out Func<string> followUp, out FriendChapter chapter,
            Func<string, FormattableString, string> render = null)
        {
            followUp = null;
            chapter = null;
            if(remote){var why=RemoteConversationBlocker(id);if(why!=null)return why;}
            else if (CityPersonState(id) != null && !CitySamePlace(id)) return "对方已经离开了，等下次见面再聊吧。";
            bool firstConversation = !HasGreeted(id);
            if (!GreetPerson(id,remote)) return "现在无法和对方交谈。";
            var def = CityPerson(id);
            int today = Clock.Today.TotalDays;
            string chatKey = id + ":casual-conversation";
            bool followup = _cityTopicDay.TryGetValue(chatKey, out int previousDay) && previousDay <= today;
            _cityTopicDay[chatKey] = today;
            if (TryFinishVenueSponsorGuideChat(id, remote) is string sponsorReply) return sponsorReply;
            if (!remote && id == LuZhi) BeginLuPersonalStory();
            if (TryRelationshipStoryChat(id, remote) is string relationshipReply) return relationshipReply;
            if (TryPartnerDateFollowUp(id) is string partnerReply)
            {
                RememberSocial(id, partnerReply);
                return partnerReply;
            }
            if (FriendChapterChat(id, out chapter) is string townReply)
            {
                // Keep an authored follow-up from being replaced by a generic introduction.
                followUp = () => null;
                return townReply;
            }
            if (firstConversation)
            {
                var npc = Npcs.All.FirstOrDefault(person => person.Id == id);
                var staff = Rosters.Get(id) ?? Residents.Get(id)?.Person;
                string name = def?.Name ?? npc?.Name ?? staff?.Name;
                if (CharacterIntroductions.TryGetValue(id, out var introduction)) return introduction;
                return npc?.FirstMeet ?? PresentText(render, (FormattableString)$"你好，叫我{name}就行。");
            }
            string text;
            if (def == null)
            {
                var staff = Rosters.Get(id) ?? Residents.Get(id)?.Person;
                text = staff != null ? StaffChat(staff) : SmallTalk(id);
            }
            else
            {
                text = CasualCityTalk(id, remote, today, render);
            }
            var person = CityPersonState(id);
            if ((followup || !remote && id == LuZhi) && CasualStoryReply(id, remote) != null)
                followUp = () => CasualStoryReply(id, remote)?.Invoke();
            if (person != null)
                person.KnownTopics = person.KnownTopics.Union(ConversationTraits(id).Select((t, i) => t.Known ? "trait:" + i : null).Where(t => t != null)).ToArray();
            return text;
        }

        private string CasualCityTalk(string id, bool remote, int today, Func<string, FormattableString, string> render)
        {
            int count = CasualTopics.Length;
            int start = (ConversationSeed(id) % count + today % count) % count;
            bool interestKnown = ConversationTraits(id)[0].Known;
            bool canDiscussFriends = Relation(id) >= AskAboutOthersMinRelation;
            string firstAvailable = null, firstUnheard = null;
            bool chattedToday = false;
            for (int offset = 0; offset < count; offset++)
            {
                string topic = CasualTopics[(start + offset) % count];
                bool heardToday = _cityTopicDay.TryGetValue(id + ":" + topic, out int day) && day == today;
                chattedToday |= heardToday;
                if (topic == "interest" && !interestKnown || topic == "friends" && !canDiscussFriends) continue;
                firstAvailable ??= topic;
                if (!heardToday) firstUnheard ??= topic;
            }
            // A different subject on the same day should still be ordinary small talk.
            return CityTalk(id, firstUnheard ?? firstAvailable, remote, awardFamiliarity: !chattedToday, render: render);
        }

        public string SharePersonalExperience(string id, Func<string, FormattableString, string> render = null)
        {
            if (FirstOutingHello(id, render) is string hello) return hello;
            string line = CasualStoryReply(id, false)?.Invoke();
            return line == null ? CityTalk(id, "work", render: render) : PresentText(render, line);
        }

        private Func<string> CasualStoryReply(string id, bool remote)
        {
            if (remote ? RemoteConversationBlocker(id) != null : CityPersonState(id) != null && !CitySamePlace(id))
                return null;
            var person = CityPersonState(id);
            var definition = CityPerson(id);
            int today = Clock.Today.TotalDays;
            if (person?.LastStoryDay == today || _lifeDays.TryGetValue(id, out int heardDay) && heardDay == today
                || _staffStoryDay.TryGetValue(id, out int staffDay) && staffDay == today) return null;
            if (person != null && definition?.Stories != null && person.StoryChapter < definition.Stories.Length
                && Relation(id) >= 5 + person.StoryChapter * 5)
                return () => remote ? CityHearStory(id, true) : HearCityPersonalStory(id);

            if (Npcs.Get(id) != null && LifeBlocker(id) == null) return () => LifeTalk(id);
            var staff = Rosters.Get(id) ?? Residents.Get(id)?.Person;
            return staff != null && StaffStoryBlocker(id) == null ? () => StaffStory(staff) : null;
        }

        private IEnumerable<FoodBatch> GiftableFoodBatches(bool meal) =>
            (meal ? Backpack.Food.Packed : Backpack.Food.Ingredient)
                .Where(b => b.Count > 0 && (!meal || b.ExpireDay >= Clock.Today.TotalDays));

        public string PersonGiftBlocker(string id)
        {
            if (IsGameOver) return "当前不能送礼";
            if (CityPersonState(id) != null && !CitySamePlace(id)) return "需要当面送礼";
            if (!HasGreeted(id)) return "先聊聊认识一下";
            var days = Npcs.Get(id) != null ? _giftDays : _staffGiftDay;
            if (days.TryGetValue(id, out int day) && Clock.Today.TotalDays - day < 3) return (3 - Clock.Today.TotalDays + day) + " 天后才能再送";
            bool food = GiftableFoodBatches(true).Any() || GiftableFoodBatches(false).Any();
            if (!Backpack.GiftLines.Any() && !food && Backpack.Food.RiceKg < .5) return "背包里没有可以送的东西";
            return null;
        }
        public string PersonGiftItemBlocker(string id, string key)
        {
            string why = PersonGiftBlocker(id);
            if (why != null) return why;
            if (string.IsNullOrEmpty(key)) return "请先点选背包中的礼物";
            if (key.StartsWith("gift:")) return Gifts.Get(key.Substring(5)) != null && Backpack.GiftCount(key.Substring(5)) > 0 ? null : "这个物品已不在背包里";
            if (key == "rice") return Backpack.Food.RiceKg >= .5 ? null : "至少需要 0.5 千克大米";
            if (key.StartsWith("lunch:") || key.StartsWith("ing:"))
            {
                bool meal = key.StartsWith("lunch:");
                string item = key.Substring(key.IndexOf(':') + 1);
                return GiftableFoodBatches(meal).Any(b => b.Id == item) ? null : meal ? "食物已用完或过期" : "食材已用完";
            }
            return "这类物品不能作为小礼物";
        }
        public bool GivePersonGift(string id, string key)
        {
            string why = PersonGiftItemBlocker(id, key);
            if (why != null) return Fail(why);
            string name; double value;
            var npc = Npcs.Get(id);
            bool preferred = false;
            if (key.StartsWith("gift:"))
            {
                var gift = Gifts.Get(key.Substring(5));
                if (!Backpack.TakeGift(gift.Id)) return Fail("礼物已经不在背包里。");
                name = gift.Name; value = gift.Price.Yuan; preferred = npc?.GiftItemId == gift.Id || CompetitionPreferredGift(id) == gift.Id || id == "res_cook" && (gift.Id == Gifts.Cig || gift.Id == Gifts.CigHi);
            }
            else if (key == "rice") { Backpack.Food.RiceKg -= .5; name = "0.5 千克大米"; value = 3; }
            else
            {
                bool meal = key.StartsWith("lunch:");
                var list = meal ? Backpack.Food.Packed : Backpack.Food.Ingredient;
                string item = key.Substring(key.IndexOf(':') + 1);
                var batch = GiftableFoodBatches(meal).Where(b => b.Id == item).OrderBy(b => b.ExpireDay).First();
                name = batch.Name;
                value = meal ? FastFoodCatalog.Packed(item)?.Price.Yuan ?? 12 : Ingredients.Get(item)?.Price.Yuan ?? 3;
                if (--batch.Count == 0) list.Remove(batch);
            }
            (npc != null ? _giftDays : _staffGiftDay)[id] = Clock.Today.TotalDays;
            double gain = Math.Min(10, Math.Max(1, value / 15) * (preferred ? 1.5 : 1));
            AddSocialRelation(id, gain);
            bool prize = key.StartsWith("gift:") && Flags.Contains("claw:got:" + key.Substring(5));
            RememberSocial(id, prize ? $"送了「{name}」。你说起抓娃娃机，对方想和你一起去试试。" : "当面送给对方「" + name + "」。");
            if (prize && CityPerson(id) != null && PreferredOuting(id) == null)
            {
                var friend = Friend(id);
                friend.NextOuting = "leisure_claw";
                friend.NextOutingUntil = Clock.Now.TotalMinutes + 7 * 1440;
            }
            ApplyCargoLimit();
            Say((CityPerson(id)?.Name ?? npc?.Name ?? "对方") + "收下了「" + name + "」。");
            return true;
        }
    }
}
