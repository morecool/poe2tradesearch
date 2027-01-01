using System;
using Xunit;

namespace Poe2TradeSearch.Tests
{
    public class AutoHideTests
    {
        private static TimeSpan At(double seconds) => TimeSpan.FromSeconds(seconds);

        private static AutoHide Shown(bool gameIsFront)
        {
            var hide = new AutoHide();
            hide.NoteGame(gameIsFront);
            hide.Restart(At(0));
            return hide;
        }

        [Fact]
        public void StaysWhileTheGameRemainsInFront()
        {
            AutoHide hide = Shown(true);
            for (int i = 1; i < 1000; i++) Assert.False(hide.ShouldHide(At(i), true, false, false, 0));
        }

        [Fact]
        public void HidesWhenTheGameComesBackToFront()
        {
            AutoHide hide = Shown(true);
            Assert.False(hide.ShouldHide(At(1), false, true, false, 0));
            Assert.True(hide.ShouldHide(At(2), true, false, false, 0));
        }

        [Fact]
        public void HidesOnReturnEvenWhileInUse()
        {
            Assert.True(Shown(false).ShouldHide(At(1), true, true, false, 0));
        }

        [Fact]
        public void UnknownForegroundIsNotAReturn()
        {
            AutoHide hide = Shown(true);
            Assert.False(hide.ShouldHide(At(1), null, false, false, 0));
            Assert.False(hide.ShouldHide(At(2), true, false, false, 0));
        }

        [Fact]
        public void ReturnCausedByTheAppIsIgnored()
        {
            AutoHide hide = Shown(true);
            Assert.False(hide.ShouldHide(At(1), false, false, false, 0));
            hide.NoteGame(true);
            Assert.False(hide.ShouldHide(At(2), true, false, false, 0));
        }

        // 시세 창을 누르는 순간 게임이 앞으로 되돌아와도 사용자가 게임으로 돌아간 것이 아니다.
        [Fact]
        public void ReturnRightAfterClickingThePriceWindowIsIgnored()
        {
            AutoHide hide = Shown(true);
            Assert.False(hide.ShouldHide(At(1), false, true, true, 5));
            Assert.False(hide.ShouldHide(At(1.2), true, true, true, 5));
            Assert.False(hide.ShouldHide(At(3), true, true, false, 5));
            Assert.False(hide.ShouldHide(At(4), false, true, false, 5));
            Assert.True(hide.ShouldHide(At(5), true, true, false, 5));
        }

        [Fact]
        public void HidesAfterTheDelay()
        {
            AutoHide hide = Shown(true);
            Assert.False(hide.ShouldHide(At(4.8), true, false, false, 5));
            Assert.True(hide.ShouldHide(At(5), true, false, false, 5));
        }

        [Fact]
        public void CountsFromTheBeginningAfterUse()
        {
            AutoHide hide = Shown(true);
            Assert.False(hide.ShouldHide(At(4), true, false, false, 5));
            Assert.False(hide.ShouldHide(At(60), true, true, false, 5));
            Assert.False(hide.ShouldHide(At(64), true, false, false, 5));
            Assert.True(hide.ShouldHide(At(65), true, false, false, 5));
        }

        [Fact]
        public void RestartCountsAgain()
        {
            AutoHide hide = Shown(true);
            hide.Restart(At(4));
            Assert.False(hide.ShouldHide(At(8), true, false, false, 5));
            Assert.True(hide.ShouldHide(At(9), true, false, false, 5));
        }
    }
}
