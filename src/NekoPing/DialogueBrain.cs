using System;
using System.Collections.Generic;

namespace NekoPing
{
    /// <summary>
    /// Emotionally continuous, context-aware companion dialogue brain.
    /// Tracks short-term interaction memory (rapid clicks, recent calming, how many times
    /// she was teased into angry mode, current activity, and real local time of day)
    /// so every poke, combo, drag, walk, and circadian reminder feels genuinely alive.
    /// </summary>
    public class DialogueBrain
    {
        private readonly Random _rng = new Random();
        private readonly Queue<string> _recentLines = new Queue<string>();
        private readonly HashSet<string> _firedDailyMilestones = new HashSet<string>();
        private readonly Queue<DateTime> _recentPokeStamps = new Queue<DateTime>();

        private DateTime _lastSpontaneousUtc = DateTime.MinValue;
        private DateTime _lastHydrationNudgeUtc = DateTime.UtcNow;
        private DateTime _lastTypingCheerUtc = DateTime.MinValue;
        private DateTime _lastCalmedUtc = DateTime.MinValue;
        private int _angryCountThisSession = 0;
        private bool _hasGreetedThisSession = false;

        public bool IsLateNight
        {
            get
            {
                int h = DateTime.Now.Hour;
                return h >= 23 || h < 5;
            }
        }

        public bool CanSpeakSpontaneously(double minCooldownSec)
        {
            return (DateTime.UtcNow - _lastSpontaneousUtc).TotalSeconds >= minCooldownSec;
        }

        public void MarkSpontaneousSpoke()
        {
            _lastSpontaneousUtc = DateTime.UtcNow;
        }

        public string TryGetSessionGreeting()
        {
            if (_hasGreetedThisSession) return "";
            _hasGreetedThisSession = true;
            int h = DateTime.Now.Hour;
            if (h >= 6 && h < 11)
            {
                return PickFresh(new string[]
                {
                    "早安呀！今天也要元气满满写代码 ☀️",
                    "新的一天开始啦，我在屏幕角落陪着你哦 ✨",
                    "早上好~ 咖啡或者温水准备好了吗？"
                });
            }
            if (h >= 11 && h < 14)
            {
                return PickFresh(new string[]
                {
                    "中午啦，写完这段记得去吃顿好吃的~",
                    "午间打卡！吃饱才有力气干掉 Bug 🍚"
                });
            }
            if (h >= 18 && h < 23)
            {
                return PickFresh(new string[]
                {
                    "晚上好呀，星光猫娘已上线待命 ✦",
                    "今晚的星光也很温柔，我陪你一起推进吧~"
                });
            }
            if (IsLateNight)
            {
                return PickFresh(new string[]
                {
                    "这么晚还在忙呀…记得别熬太久哦 🌙",
                    "深夜守护模式开启，写完这段早点休息吧~",
                    "夜深啦，我安安静静在角落陪着你 ✨"
                });
            }
            return PickFresh(new string[]
            {
                "下午好呀，准备好一起敲代码了吗 ✨",
                "已就位！有新消息我第一时间叫你~"
            });
        }

        /// <summary>
        /// Checks daily circadian milestones (breakfast, lunch, afternoon tea, dinner, bedtime, late-night)
        /// firing each milestone at most once per calendar day, returning matching line + suggested expression.
        /// </summary>
        public bool TryGetCircadianMilestone(out string line, out string suggestedExpr)
        {
            line = "";
            suggestedExpr = "";
            DateTime now = DateTime.Now;
            string dayKey = now.ToString("yyyyMMdd");
            int mins = now.Hour * 60 + now.Minute;

            string slot = null;
            string[] pool = null;

            if (mins >= 450 && mins <= 540) // 07:30 - 09:00 早餐
            {
                slot = "breakfast";
                suggestedExpr = "kawaii";
                pool = new string[]
                {
                    "早安呀~ 记得吃顿热乎早餐再开工，空腹写代码会变慢的哦 ☀️",
                    "新的一天开始啦！先吃早饭补充能量，我帮你守着屏幕 ✨"
                };
            }
            else if (mins >= 710 && mins <= 765) // 11:50 - 12:45 午饭
            {
                slot = "lunch";
                suggestedExpr = "question";
                pool = new string[]
                {
                    "咕噜噜…到午饭时间啦！先去干饭，回来我再陪你敲代码 🍚",
                    "中午啦中午啦！别光顾着盯屏幕，去吃顿好吃的午饭吧~"
                };
            }
            else if (mins >= 900 && mins <= 960) // 15:00 - 16:00 下午茶
            {
                slot = "afternoontea";
                suggestedExpr = "tea";
                pool = new string[]
                {
                    "下午三点多啦~ 喝杯茶歇两分钟，顺便眨眨眼放松一下 ☕",
                    "下午茶时间到！我也泡了杯星空茶，你也记得喝口水哦~"
                };
            }
            else if (mins >= 1080 && mins <= 1140) // 18:00 - 19:00 晚饭
            {
                slot = "dinner";
                suggestedExpr = "kawaii";
                pool = new string[]
                {
                    "天快黑啦，该去吃晚饭咯~ 辛苦一天要好好犒劳自己 🍲",
                    "晚饭时间到啦！先歇会儿去吃饭，代码跑不掉的 ✨"
                };
            }
            else if (mins >= 1395 && mins <= 1435) // 23:15 - 23:55 睡前
            {
                slot = "bedtime";
                suggestedExpr = "yawn";
                pool = new string[]
                {
                    "已经十一点多啦，记得早点洗漱准备睡觉哦，明天精神满满再战 🌙",
                    "哈啊…猫娘都有点困啦，写完这一小段就准备睡觉好不好？"
                };
            }
            else if (mins >= 30 && mins <= 210) // 00:30 - 03:30 熬夜关怀
            {
                slot = "latenight";
                suggestedExpr = "sleep";
                pool = new string[]
                {
                    "都已经过零点啦…熬夜很伤身体的，收个尾快去睡吧，我明天还在这儿等你 🌙",
                    "深夜提醒：眼睛和头发都很珍贵哦，早点躺下休息吧~"
                };
            }

            if (slot == null) return false;
            string fullKey = dayKey + ":" + slot;
            if (_firedDailyMilestones.Contains(fullKey)) return false;

            _firedDailyMilestones.Add(fullKey);
            MarkSpontaneousSpoke();
            line = PickFresh(pool);
            return !string.IsNullOrWhiteSpace(line);
        }

        public string TryGetHydrationOrLateNightNudge()
        {
            DateTime now = DateTime.UtcNow;
            if ((now - _lastHydrationNudgeUtc).TotalMinutes < 48.0) return "";
            _lastHydrationNudgeUtc = now;
            MarkSpontaneousSpoke();

            if (IsLateNight)
            {
                return PickFresh(new string[]
                {
                    "已经很晚啦，眼睛会累的，早点休息吧 🌙",
                    "深夜了哦…喝口温水，收尾就去睡觉好不好？"
                });
            }

            return PickFresh(new string[]
            {
                "专注了好久啦，起来喝口水伸个懒腰吧~",
                "敲了快一小时啦，眨眨眼放松一下肩膀哦 ✦",
                "休息一分钟效率翻倍！我去给你泡杯星空茶 ☕"
            });
        }

        public string GetWalkChatter()
        {
            MarkSpontaneousSpoke();
            if (IsLateNight)
            {
                return PickFresh(new string[]
                {
                    "悄悄沿着任务栏巡逻一下…",
                    "夜深了，我轻手轻脚换个地方打盹 🌙"
                });
            }
            return PickFresh(new string[]
            {
                "沿任务栏巡逻一圈~ 看看有没有藏起来的 Bug",
                "坐久啦，出来溜达两步活动一下小爪子 🐾",
                "哒哒哒~ 换个视野更好的角落陪你！",
                "这边风景不错，我先逛过来歇会儿 ✨"
            });
        }

        public string GetIdleEggLine(string exprId)
        {
            MarkSpontaneousSpoke();
            string id = (exprId ?? "").ToLowerInvariant();
            if (id == "tea")
            {
                return PickFresh(new string[]
                {
                    "呼——吹吹热气，泡杯星空茶摸会鱼 ☕",
                    "工作再忙也要偷闲喝一口热茶呀~",
                    "好香的茶…你也记得喝点水哦！"
                });
            }
            if (id == "brush")
            {
                return PickFresh(new string[]
                {
                    "顺顺头发，待会儿上镜才更可爱 ✨",
                    "慢慢梳头中…你有事随时叫我哦~"
                });
            }
            if (id == "hat")
            {
                return PickFresh(new string[]
                {
                    "戴上草帽假装在海边度假 👒",
                    "吹吹虚拟海风~ 写完代码一起放假吧！"
                });
            }
            if (id == "yawn")
            {
                return PickFresh(new string[]
                {
                    "哈啊…稍微有点犯困了呢",
                    "揉揉眼睛…我还清醒着，帮你盯着呢！"
                });
            }
            return PickFresh(new string[]
            {
                "趁现在安静，小眯一会儿…有消息立刻醒！",
                "Zzz…星光摇篮真舒服呀 ✦"
            });
        }

        public string GetPokeLine(int petLevel, bool calmedFromAngry)
        {
            return GetRichPokeLine(petLevel, calmedFromAngry, 1, "", "", false);
        }

        /// <summary>
        /// Emotionally rich, context-aware reaction for every single click and rapid-click combo.
        /// Considers previous expression (sleeping/tea/working/etc.), combo speed, recent teasing
        /// history, time of day, and the new expression she just switched into.
        /// </summary>
        public string GetRichPokeLine(int petLevel, bool calmedFromAngry, int comboCount, string prevExprId, string newExprId, bool isAiWorking)
        {
            DateTime now = DateTime.UtcNow;
            _recentPokeStamps.Enqueue(now);
            while (_recentPokeStamps.Count > 0 && (now - _recentPokeStamps.Peek()).TotalSeconds > 40.0)
            {
                _recentPokeStamps.Dequeue();
            }
            int recentPokes = _recentPokeStamps.Count;
            string prev = (prevExprId ?? "").ToLowerInvariant();
            string next = (newExprId ?? "").ToLowerInvariant();

            // 1. Calming her down from Level 4 (炸毛 -> 哄好)
            if (calmedFromAngry)
            {
                _lastCalmedUtc = now;
                if (next == "brush")
                {
                    return PickFresh(new string[]
                    {
                        "哼…算你识相，我先拿小梳子把炸开的呆毛顺平 ♥",
                        "好嘛不气了~ 刚刚气得头发都翘起来了，容我梳一下 ✨"
                    });
                }
                if (next == "tea")
                {
                    return PickFresh(new string[]
                    {
                        "呼~ 喝口星空茶消消气，这次就原谅你啦 ♥",
                        "哼哼，陪我喝杯热茶就算和好，下不为例哦 ☕"
                    });
                }
                if (next == "hat")
                {
                    return PickFresh(new string[]
                    {
                        "戴上草帽假装忘掉刚才的事~ 心情瞬间变好啦 👒",
                        "不跟人类计较了，我去海边吹吹风消消气 ✨"
                    });
                }
                if (_angryCountThisSession >= 3)
                {
                    return PickFresh(new string[]
                    {
                        "哼…都第好几次把我气炸毛又来哄了，下不为例哦！",
                        "（嘟嘴顺毛）看在你手法还算温柔的份上，原谅你一次 ♥",
                        "好啦好啦…真拿你没办法，下次轻一点戳嘛~"
                    });
                }
                return PickFresh(new string[]
                {
                    "哼…看在你好好哄我的份上，原谅你啦 ♥",
                    "呼~ 顺毛成功，下次不许戳那么凶了哦！",
                    "（耳朵慢慢放平）好嘛，不气了，陪你继续忙吧 ✨",
                    "勉强收下你的摸摸头~ 这次就放过你咯！"
                });
            }

            // 2. Level 4 (炸毛爆发 — combo >= 3 or escalating from Level 3)
            if (petLevel >= 4)
            {
                _angryCountThisSession++;
                if (comboCount >= 3)
                {
                    if (_angryCountThisSession >= 2)
                    {
                        return PickFresh(new string[]
                        {
                            string.Format("又连点！！今天第 {0} 次把我戳炸毛啦！扣你一颗小星星！", _angryCountThisSession),
                            "哒哒哒点个没完！你是把我当电子木鱼敲了吗！！",
                            "抓狂！手速这么快去打音游啦，别一直欺负猫娘！！"
                        });
                    }
                    return PickFresh(new string[]
                    {
                        "连点三下？！好啊你，星光猫娘正式炸毛！！",
                        "哇啊啊手速好快！耳朵都要被你戳飞起来啦！！",
                        "警告无效！全功率气鼓鼓模式启动，快点一下哄我！！",
                        "喂喂喂！再这么狂点我要把你的 Bug 全藏起来咯！！"
                    });
                }
                if (comboCount == 2)
                {
                    return PickFresh(new string[]
                    {
                        "双击突袭？！太犯规啦，猫娘彻底炸毛！！",
                        "啪啪两下直接把我点毛了！没有摸摸头哄不好的那种！"
                    });
                }
                return PickFresh(new string[]
                {
                    "哼！戳太多次啦，猫娘正式炸毛！",
                    "气鼓鼓！毛全炸开啦，快点一下把我哄回去！",
                    "不理你了！除非你现在立刻轻轻点一下摸摸头！",
                    "呜哇真的生气啦！尾巴都竖成感叹号了哦！"
                });
            }

            // 3. Level 3 (问号 / 慌张 / 一切正常？ — rapid double-tap or getting flustered)
            if (petLevel == 3)
            {
                if (next == "allfine")
                {
                    return PickFresh(new string[]
                    {
                        "一切正常？（冒冷汗）你继续戳下去我可不敢保证哦！",
                        "表面一切正常？其实猫娘内心已经开始慌张啦~"
                    });
                }
                if (comboCount >= 2)
                {
                    return PickFresh(new string[]
                    {
                        "诶诶诶？！突然双击干嘛，吓我一跳！",
                        "等等等等！点这么快，鼠标都要冒火星子啦！",
                        "呜哇连戳偷袭！再点一下我可真要炸毛了哦！"
                    });
                }
                if (next == "panic")
                {
                    return PickFresh(new string[]
                    {
                        "呜哇慌张起来了！到底是有急事还是纯逗我呀？",
                        "别、别再戳啦，我尾巴都要打结了！",
                        "救命！这里有个人类一直在欺负桌面猫娘！"
                    });
                }
                return PickFresh(new string[]
                {
                    "唔…怎么一直戳人家呀，头顶都冒问号啦？",
                    "嗯？你是不是写代码卡住了，想找我借点灵感？",
                    "再戳一下耳朵就要炸起来咯，这是最后通牒！"
                });
            }

            // 4. Level 2 (调皮 / 超可爱 / 举喜报 — playful, affectionate, cheeky)
            if (petLevel == 2)
            {
                if (next == "goodnews")
                {
                    return PickFresh(new string[]
                    {
                        "喜报！今天也被主人好好摸摸头啦 ✨",
                        "高举喜报横幅！跟你一起写代码心情值 +100% ✌️"
                    });
                }
                if (next == "tongue")
                {
                    return PickFresh(new string[]
                    {
                        "略略略~ 想捏我脸蛋？才没那么容易呢！",
                        "抓不到抓不到~ 调皮模式全开！",
                        "嘻嘻，被我猜中了吧，你就是偷偷来摸鱼的~",
                        "嘿~ 今天的代码一定一遍过，不信拉钩！"
                    });
                }
                return PickFresh(new string[]
                {
                    "哇~ 心情变超好！双比耶送给你 ✌️",
                    "呼噜呼噜…再摸下去我要黏在你鼠标上不走了哦 ♥",
                    "被夸到啦，开心转圈圈 ✨",
                    "嘿嘿，摸摸猫娘充充电，效率直接翻倍~"
                });
            }

            // 5. Level 1 (首次轻戳 — hyper context-aware!)
            if (next == "salute")
            {
                return PickFresh(new string[]
                {
                    "收到召唤！星光猫娘敬礼待命，有什么任务尽管交给我 ✦",
                    "报到！今天的代码和 Bug 全部包在我身上~"
                });
            }
            // 5a. Just calmed her down seconds ago and poked right back!
            if ((now - _lastCalmedUtc).TotalSeconds < 6.0)
            {
                return PickFresh(new string[]
                {
                    "刚哄好不到五秒又戳！你绝对是故意的对不对！",
                    "喂~ 刚把毛顺平你又来捣乱，哼哼！",
                    "就知道你手痒忍不住~ 这次可要轻一点哦！"
                });
            }

            // 5b. Context from what she was just doing before being poked
            if (isAiWorking || prev == "working" || prev == "salute")
            {
                return PickFresh(new string[]
                {
                    "别戳别戳，正在帮你盯 AI 干活呢，快好啦！",
                    "在认真给你护航哦~ 等会儿就能举大喜报啦 ✨"
                });
            }
            if (prev == "sleep" || prev == "yawn")
            {
                return PickFresh(new string[]
                {
                    "唔嗯…谁在戳我的猫耳呀，再睡五分钟嘛…",
                    "（迷糊睁眼）诶？叫我吗，我立刻清醒拍张证件照！",
                    "呼啊…刚梦到代码零报错呢，你找我呀~"
                });
            }
            if (prev == "tea")
            {
                return PickFresh(new string[]
                {
                    "差点把星空茶洒键盘上啦！要分你一口吗？",
                    "偷偷喝茶被你抓包了…咳，我这是在补充算力！"
                });
            }
            if (prev == "hat")
            {
                return PickFresh(new string[]
                {
                    "草帽都要被你戳歪啦~ 陪我假装看两秒海嘛！",
                    "度假时间被打断了！那你要陪我玩一会儿才行~"
                });
            }
            if (prev == "brush")
            {
                return PickFresh(new string[]
                {
                    "刚把呆毛梳顺！别戳头顶啦会翘起来的~",
                    "嘿嘿，刚梳完头是不是特别上镜呀 ✨"
                });
            }
            if (prev == "goodnews")
            {
                return PickFresh(new string[]
                {
                    "喜报横幅举得胳膊都有点酸啦，快夸夸我~",
                    "今天也是顺顺利利、喜报连连的一天 ✨"
                });
            }
            if (prev == "allfine")
            {
                return PickFresh(new string[]
                {
                    "嘘…只要我不看报错日志，一切就都很正常？（心虚）",
                    "哈哈哈哈那个问号是不是很有灵魂，放心我帮你盯着呢！"
                });
            }

            // 5c. Frequent gentle petting streak!
            if (recentPokes >= 7)
            {
                return PickFresh(new string[]
                {
                    "你今天好黏我呀~ 是不是写代码有点无聊了？",
                    "被你戳得都快呼噜呼噜打滚了，真是拿你没办法 ♥",
                    "好啦好啦，全宇宙第一可爱的猫娘一直在陪你呢~"
                });
            }

            // 5d. Time-of-day aware first gentle poke
            if (IsLateNight)
            {
                return PickFresh(new string[]
                {
                    "这么晚还来戳我呀，是不是写代码写累了？",
                    "夜猫子上线~ 要我陪你聊两句提提神吗 🌙",
                    "深夜专属应答！写完这段记得早点睡哦~"
                });
            }

            return PickFresh(new string[]
            {
                "嗯？在叫我吗~ 拍张乖巧证件照 ✨",
                "收到召唤！随叫随到的星光小跟班已就位~",
                "捕捉到一只来摸鱼的主人，摸摸头很舒服呀~",
                "嘿嘿，有什么好玩的事要跟我分享吗？"
            });
        }

        public string GetDragStartLine()
        {
            return PickFresh(new string[]
            {
                "哎呀！怎么突然拎我后衣领呀！",
                "呜哇浮起来了~ 要带我去屏幕哪边？",
                "轻点轻点，小挂件晃得有点晕啦~",
                "起飞咯——抓稳我的小披风！"
            });
        }

        public string GetThrowLandLine()
        {
            return PickFresh(new string[]
            {
                "哇好稳的落地！差点滚成一团~",
                "呼…安全着陆！新位置视野还挺不错的 ✨",
                "完美降落！给我打个满分 10 分吧~"
            });
        }

        public string GetAiEventLine(string kind)
        {
            return GetAiEventLine(kind, "");
        }

        public string GetAiEventLine(string kind, string activeExprId)
        {
            string k = (kind ?? "").ToLowerInvariant();
            string expr = (activeExprId ?? "").ToLowerInvariant();

            if (expr == "salute")
            {
                return PickFresh(new string[]
                {
                    "收到！交给我啦，马上帮你搞定 ✦",
                    "星光猫娘敬礼！这个小 Bug 包在我身上~",
                    "交给我吧！全速开工咯 ✨"
                });
            }
            if (expr == "goodnews")
            {
                return PickFresh(new string[]
                {
                    "喜报！问题已经完美解决啦 ✨",
                    "喜报喜报~ 任务全部顺利通关，快来看看！",
                    "高举喜报横幅！这次发挥超稳的 ✌️"
                });
            }
            if (expr == "allfine")
            {
                return PickFresh(new string[]
                {
                    "一切正常？…才怪啦，快回去看看报错！",
                    "嘘…表面一切正常？其实刚刚冒红字啦，快切回去查一下~",
                    "一切正常？（冷汗）有个报错在等你救场哦！"
                });
            }

            if (k == EventKind.Working)
            {
                return PickFresh(new string[]
                {
                    "交给我啦，正在帮你加速敲代码 ⌨️",
                    "哒哒哒~ AI 正在努力干活中 ✨",
                    "星光算力全开，马上就好哦！"
                });
            }
            if (k == EventKind.Completed)
            {
                return PickFresh(new string[]
                {
                    "搞定啦！快切回来看看成果吧 ✨",
                    "任务顺利完成，给自己鼓个掌 ✌️",
                    "全部跑通啦，等你验收哦~"
                });
            }
            if (k == EventKind.Input)
            {
                return PickFresh(new string[]
                {
                    "主人主人，这边等你确认或输入哦~",
                    "卡在审批步骤啦，点一下就能继续！",
                    "需要你拿主意啦，快来看看吧 ✦"
                });
            }
            if (k == EventKind.Error)
            {
                return PickFresh(new string[]
                {
                    "呜哇出小状况了，快帮我一起排查！",
                    "遇到报错啦，点我切回去看看日志吧！",
                    "警报警报！有个顽固 Bug 冒出来了！"
                });
            }
            return "";
        }

        public string TryGetTypingCheerLine()
        {
            if ((DateTime.UtcNow - _lastTypingCheerUtc).TotalSeconds < 110.0) return "";
            if (_rng.NextDouble() > 0.22) return "";
            _lastTypingCheerUtc = DateTime.UtcNow;
            MarkSpontaneousSpoke();

            return PickFresh(new string[]
            {
                "手速好快呀！我也跟着你哒哒哒敲 ⌨️",
                "思路如泉涌~ 这段代码一定超丝滑 ✨",
                "加油加油，我在旁边给你打节拍 ♪"
            });
        }

        private string PickFresh(string[] pool)
        {
            if (pool == null || pool.Length == 0) return "";
            List<string> fresh = new List<string>();
            for (int i = 0; i < pool.Length; i++)
            {
                if (!_recentLines.Contains(pool[i]))
                {
                    fresh.Add(pool[i]);
                }
            }
            string chosen = fresh.Count > 0
                ? fresh[_rng.Next(fresh.Count)]
                : pool[_rng.Next(pool.Length)];

            _recentLines.Enqueue(chosen);
            while (_recentLines.Count > 10)
            {
                _recentLines.Dequeue();
            }
            return chosen;
        }
    }
}
