using System.ComponentModel;
using MementoMori.Ortega.Share.Data.Global;
using MementoMori.Ortega.Share.Enums;
using MementoMori.Ortega.Share.Master.Attributes;
using MessagePack;

namespace MementoMori.Ortega.Share.Master.Data
{
    [MessagePackObject(true)]
    [Description("キャラクタープロフィール")]
    public class CharacterProfileMB : MasterBookBase
    {
        [Description("誕生日")]
        [PropertyOrder(4)]
        public int Birthday { get; }

        [Description("誕生日リスト")]
        [PropertyOrder(22)]
        public IReadOnlyList<int> Birthdays { get; }

        [Description("血液型")]
        [PropertyOrder(5)]
        public CharacterBloodType BloodType { get; }

        [Description("血液型リスト")]
        [PropertyOrder(23)]
        public IReadOnlyList<int> BloodTypes { get; }

        [Description("CV(JP)キー")]
        [PropertyOrder(10)]
        public string CharacterVoiceJPKey { get; }

        [Description("CV(JP)キーリスト")]
        [PropertyOrder(24)]
        public IReadOnlyList<string> CharacterVoiceJPKeys { get; }

        [PropertyOrder(11)]
        [Description("CV(US)キー")]
        public string CharacterVoiceUSKey { get; }

        [Description("CV(US)キーリスト")]
        [PropertyOrder(25)]
        public IReadOnlyList<string> CharacterVoiceUSKeys { get; }

        [PropertyOrder(7)]
        [Description("説明キー")]
        public string DescriptionKey { get; }

        [PropertyOrder(6)]
        [Description("専属武具の欠片ID")]
        public long EquipmentCompositeId { get; }

        [PropertyOrder(17)]
        [Description("新キャラ演出メッセージ2キー")]
        public string GachaResultMessage2Key { get; }

        [Description("身長")]
        [PropertyOrder(2)]
        public int Height { get; }

        [Description("身長リスト")]
        [PropertyOrder(20)]
        public IReadOnlyList<int> Heights { get; }

        [Description("複数キャラ表示フラグ")]
        [PropertyOrder(26)]
        public bool IsMultipleCharacterDisplay { get; }

        [PropertyOrder(12)]
        [Description("ラメント(JP)キー")]
        public string LamentJPKey { get; }

        [PropertyOrder(13)]
        [Description("ラメント(US)キー")]
        public string LamentUSKey { get; }

        [PropertyOrder(18)]
        [Description("日本語キャラソン歌詞")]
        public string LyricsJPKey { get; }

        [Description("英語キャラソン歌詞")]
        [PropertyOrder(19)]
        public string LyricsUSKey { get; }

        [Description("動画配信サイトURL(JP)")]
        [PropertyOrder(8)]
        [Nest(false, 0)]
        public TranslatedText MovieJpUrl { get; }

        [PropertyOrder(9)]
        [Description("動画配信サイトURL(US)")]
        [Nest(false, 0)]
        public TranslatedText MovieUsUrl { get; }

        [Description("歌手(JP)キー")]
        [PropertyOrder(14)]
        public string VocalJPKey { get; }

        [Description("歌手(US)キー")]
        [PropertyOrder(15)]
        public string VocalUSKey { get; }

        [Description("体重")]
        [PropertyOrder(3)]
        public int Weight { get; }

        [Description("体重リスト")]
        [PropertyOrder(21)]
        public IReadOnlyList<int> Weights { get; }

        [Description("検索ワード(JP)")]
        [PropertyOrder(16)]
        public IReadOnlyList<string> SearchKeywordsJP { get; }

        [Description("切替タブ名キーリスト")]
        [PropertyOrder(27)]
        public IReadOnlyList<string> SwitchButtonNameKeys { get; }

        [SerializationConstructor]
        public CharacterProfileMB(long id, bool? isIgnore, string memo, int birthday, CharacterBloodType bloodType, string characterVoiceJPKey, string characterVoiceUSKey, long equipmentCompositeId,
            int height, string descriptionKey, string vocalJPKey, string vocalUSKey, string lamentJPKey, string lamentUSKey, int weight, TranslatedText movieJpUrl, TranslatedText movieUsUrl,
            string gachaResultMessage2Key, string lyricsJPKey, string lyricsUSKey, IReadOnlyList<string> searchKeywordsJP = null,
            IReadOnlyList<int> heights = null, IReadOnlyList<int> weights = null, IReadOnlyList<int> birthdays = null, IReadOnlyList<int> bloodTypes = null,
            IReadOnlyList<string> characterVoiceJPKeys = null, IReadOnlyList<string> characterVoiceUSKeys = null, bool isMultipleCharacterDisplay = false,
            IReadOnlyList<string> switchButtonNameKeys = null)
            : base(id, isIgnore, memo)
        {
            Birthday = birthday;
            BloodType = bloodType;
            CharacterVoiceJPKey = characterVoiceJPKey;
            CharacterVoiceUSKey = characterVoiceUSKey;
            EquipmentCompositeId = equipmentCompositeId;
            Height = height;
            DescriptionKey = descriptionKey;
            VocalJPKey = vocalJPKey;
            VocalUSKey = vocalUSKey;
            LamentJPKey = lamentJPKey;
            LamentUSKey = lamentUSKey;
            Weight = weight;
            MovieJpUrl = movieJpUrl;
            MovieUsUrl = movieUsUrl;
            GachaResultMessage2Key = gachaResultMessage2Key;
            LyricsJPKey = lyricsJPKey;
            LyricsUSKey = lyricsUSKey;
            SearchKeywordsJP = searchKeywordsJP;
            Heights = heights;
            Weights = weights;
            Birthdays = birthdays;
            BloodTypes = bloodTypes;
            CharacterVoiceJPKeys = characterVoiceJPKeys;
            CharacterVoiceUSKeys = characterVoiceUSKeys;
            IsMultipleCharacterDisplay = isMultipleCharacterDisplay;
            SwitchButtonNameKeys = switchButtonNameKeys;
        }

        public CharacterProfileMB() : base(0L, null, null)
        {
        }
    }
}
