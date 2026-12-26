using System;
using System.Collections.Generic;

namespace SeerPin
{
    // Offline revival / undying knowledge distilled from SeerAPI (api-data snapshot).
    // No runtime network access. Flags describe what a species CAN do, never proof
    // of what happened on screen; live evidence still comes from gauge + turn icons.
    [Flags]
    internal enum RevivalFlags
    {
        None=0,
        SelfRevive=1,   // can come back to life itself after dying
        AllyRevive=2,   // can revive a fallen teammate
        Undying=4,      // survives lethal damage retaining HP / immune to lethal
        MultiLife=8,    // extra life / summon continuation (e.g. 辛, executors)
        SelfErase=16    // its own effect erases itself (cannot be revived)
    }

    internal sealed class RevivalInfo
    {
        internal readonly int Id;
        internal readonly string Name, Hint;
        internal readonly RevivalFlags Flags;
        internal RevivalInfo(int id,string name,RevivalFlags flags,string hint) { Id=id; Name=name; Flags=flags; Hint=hint; }
    }

    internal static class RevivalData
    {
        private static readonly RevivalInfo[] Table=new RevivalInfo[]
        {
            new RevivalInfo(1905,"珀修斯",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2751,"太玄木灵龙",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2769,"真龙·无上",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2807,"黄金龙鹰",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2824,"赫尔卡",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2832,"罗迪尼奥",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2858,"萌伊优",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2872,"圣能·生命",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2878,"剑魂·特兰西",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2901,"月之女骑士",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2916,"圣魂奥斯卡",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2921,"凯撒奥拉夫",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2968,"绝灭魔龙",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2987,"重生之翼",(RevivalFlags)2,"复活队友"),
            new RevivalInfo(2989,"卡多奇",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(2993,"海神·波塞冬",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3021,"跃乾龙马",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3024,"阿耶尼",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3074,"仁天之君·刘备",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3118,"索比斯",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3141,"深渊狱神·哈迪斯",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3239,"神圣龙鹰",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3259,"诶西斯",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3311,"圣光灵神",(RevivalFlags)1,"自我复活"),
            new RevivalInfo(3318,"炽羽炎凰·朱雀",(RevivalFlags)1,"自我复活"),
            new RevivalInfo(3352,"灭世主",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3375,"不死魂王",(RevivalFlags)5,"自我复活/免死锁血"),
            new RevivalInfo(3394,"青竹龙曜",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3467,"不灭·艾恩斯",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3474,"牧魂祭司",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3506,"惊涛海皇·波塞冬",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3521,"拜斯",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3539,"混沌布莱克",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3558,"白羽剑魂·特兰西",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3635,"莱瑞尔",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3642,"极天之翼·托鲁克",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3646,"葬生之莲",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3727,"奥丽莎",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3741,"上古魔尊·库贝萨",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3748,"圣焰·菲格罗亚",(RevivalFlags)1,"自我复活"),
            new RevivalInfo(3768,"肯佩斯",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3785,"怨恚魂王",(RevivalFlags)1,"自我复活"),
            new RevivalInfo(3788,"混元天尊",(RevivalFlags)8,"双命/召唤"),
            new RevivalInfo(3806,"葬生魔莲",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3843,"巍",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3850,"卡迪",(RevivalFlags)1,"自我复活"),
            new RevivalInfo(3855,"卡迪亚",(RevivalFlags)1,"自我复活"),
            new RevivalInfo(3864,"圣念·卡迪亚",(RevivalFlags)1,"自我复活"),
            new RevivalInfo(3896,"伽玛星魂",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3914,"朝颜",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3929,"夕颜",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(3972,"伊莱",(RevivalFlags)1,"自我复活"),
            new RevivalInfo(4002,"御象灵尊",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4020,"哀狂达尔",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4063,"箩比",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4066,"清荷·花信",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4089,"沙拉曼德",(RevivalFlags)1,"自我复活"),
            new RevivalInfo(4092,"诶西欧",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4094,"樱",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4135,"愈灵·克丽娅",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4136,"格里菲",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4184,"贝狄薇尔",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4189,"凌雪·樱",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4193,"可岚",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4200,"阿莱克托",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4214,"珀拉修斯",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4258,"环·源",(RevivalFlags)8,"双命/召唤"),
            new RevivalInfo(4301,"风魔之骸",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4351,"米欧",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4390,"玖莉娜",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4415,"月光·阿尔达拉",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4429,"泰姆雷",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4454,"爵刻·黑沃德",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4485,"烛鬼",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4498,"天后·弗丽嘉",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4499,"德布比特",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4540,"堕魂之手",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4545,"多菲",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4596,"索恩",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4604,"萨芙凯特",(RevivalFlags)0,""),
            new RevivalInfo(4618,"佩洛瑟斯",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4629,"霜之荆棘·蒙鲁特",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4659,"芙拉尔",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4672,"月光·阿尔莫尼",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4800,"无极圣武",(RevivalFlags)0,""),
            new RevivalInfo(4857,"戟决先锋",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4885,"灰蛾",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4890,"B-12",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4911,"星光·艾欧丽娅",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4912,"生之焰·灰蛾",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4918,"波比提尔",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(4925,"米罗博士",(RevivalFlags)2,"复活队友"),
            new RevivalInfo(5000,"圣灵谱尼",(RevivalFlags)4,"免死锁血"),
            new RevivalInfo(13311,"圣光灵神SP",(RevivalFlags)4,"免死锁血"),
        };

        private static Dictionary<int,RevivalInfo> byId;
        private static Dictionary<string,RevivalInfo> byName;
        private static void Ensure()
        {
            if(byId!=null) return;
            var i=new Dictionary<int,RevivalInfo>();
            var n=new Dictionary<string,RevivalInfo>();
            foreach(RevivalInfo info in Table) { i[info.Id]=info; if(!n.ContainsKey(info.Name)) n.Add(info.Name,info); }
            byId=i; byName=n;
        }
        internal static RevivalInfo Find(int petId)
        {
            Ensure();
            RevivalInfo info; return byId.TryGetValue(petId,out info) ? info : null;
        }
        internal static RevivalInfo FindByName(string name)
        {
            if(string.IsNullOrEmpty(name)) return null;
            Ensure();
            RevivalInfo info; return byName.TryGetValue(name,out info) ? info : null;
        }
        internal static int Count { get { return Table.Length; } }
        internal static RevivalInfo[] All { get { return Table; } }
    }
}
