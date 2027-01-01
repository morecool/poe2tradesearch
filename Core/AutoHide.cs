using System;

namespace Poe2TradeSearch
{
    /// <summary>
    /// 시세 창을 언제 숨길지 정한다. 이벤트는 빠질 수 있으므로 지금 상태를 주기적으로 넘겨받아 판단한다.
    /// 화면 코드를 쓰지 않으므로 tests/에서 검사한다.
    /// </summary>
    internal sealed class AutoHide
    {
        private bool mGameWasFront;
        private TimeSpan mIdleSince;

        /// <summary>시간을 처음부터 다시 잰다.</summary>
        internal void Restart(TimeSpan now)
        {
            mIdleSince = now;
        }

        /// <summary>지금 게임이 앞에 있는지만 기억한다. 창을 띄운 순간이나 앱이 직접 게임을 앞으로 보낸 경우에는 숨기지 않는다.</summary>
        internal void NoteGame(bool gameIsFront)
        {
            mGameWasFront = gameIsFront;
        }

        /// <param name="gameIsFront">맨 앞 창이 게임인지. 창이 바뀌는 중이라 알 수 없으면 null</param>
        /// <param name="inUse">마우스가 창 위에 있거나, 입력 중이거나, 검색 중</param>
        /// <param name="ownClick">방금 누른 곳이 시세 창인지. 이때 게임이 앞으로 와도 사용자가 게임으로 돌아간 것이 아니다.</param>
        /// <param name="delaySeconds">0 이하면 시간으로는 숨기지 않는다</param>
        internal bool ShouldHide(TimeSpan now, bool? gameIsFront, bool inUse, bool ownClick, int delaySeconds)
        {
            bool returnedToGame = gameIsFront == true && !mGameWasFront;
            if (gameIsFront.HasValue) mGameWasFront = gameIsFront.Value;
            if (returnedToGame && !ownClick) return true;

            if (inUse) mIdleSince = now;
            return delaySeconds > 0 && !inUse && now - mIdleSince >= TimeSpan.FromSeconds(delaySeconds);
        }
    }
}
