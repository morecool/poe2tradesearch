using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class ItemTextTests
    {
        [Theory]
        [InlineData("지휘관 검\r\n--------\r\n요구 사항: 레벨 55, 힘 70\r\n--------\r\n아이템 레벨: 81", "55")]
        [InlineData("지휘관 검\n--------\n요구 사항:\n레벨: 62\n힘: 70\n--------\n아이템 레벨: 81", "62")]
        [InlineData("Sword\n--------\nRequires: Level 65 (unmet), 157 Str\n--------\nItem Level: 81", "65")]
        [InlineData("Sword\n--------\nRequirements:\nLevel: 65\nStr: 50\n--------\nItem Level: 81", "65")]
        [InlineData("젬\n--------\n레벨: 20 (최대)\n--------\n요구 사항: 레벨 90, 지능 100", "90")]
        // 요구 레벨이 없는 아이템에 아이템 레벨이나 옵션의 수치를 넣으면 안 된다.
        [InlineData("반지\n--------\n아이템 레벨: 81\n--------\n능력치 요구 사항 10% 감소\n모든 근접 스킬 레벨 +3", "")]
        [InlineData("장갑\n--------\n요구 사항: 힘 70\n--------\n아이템 레벨: 81", "")]
        [InlineData("", "")]
        [InlineData(null, "")]
        public void 착용_레벨을_읽는다(string text, string expected)
        {
            Assert.Equal(expected, ItemText.RequiredLevel(text));
        }
    }
}
