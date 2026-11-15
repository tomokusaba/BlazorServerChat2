using System.Collections.Concurrent;
namespace BlazorServerChat2.Data
{
    /// <summary>
    /// チャットルームに何人いるか管理するクラス
    /// SingletonでDIすることを想定
    /// </summary>
    public class Room
    {
        /// <summary>
        /// 在室管理辞書
        /// </summary>
        public ConcurrentDictionary<string, DateTime> room = new();
        /// <summary>
        /// 在室人数
        /// </summary>
        public int roomCount => room.Count;
        public IEnumerable<string> roomNames => room.Keys.ToArray();


        /// <summary>
        /// 入室したときの処理
        /// 在室管理辞書に追加して在室人数を更新する
        /// </summary>
        /// <param name="userid">入室したユーザID</param>
        public void SendMsg(string userid)
        {
            if (string.IsNullOrWhiteSpace(userid))
            {
                return;
            }
            room[userid] = DateTime.UtcNow;
        }

        /// <summary>
        /// 退室したときの処理
        /// 在室管理辞書から削除して在室人数を更新する
        /// </summary>
        /// <param name="userid">退室したユーザID</param>
        public void LeaveRoom(string userid)
        {
            if (string.IsNullOrWhiteSpace(userid))
            {
                return;
            }
            room.TryRemove(userid, out _);
        }

        //private void NotifyStateChanged() => OnChange?.Invoke();

    }

}
