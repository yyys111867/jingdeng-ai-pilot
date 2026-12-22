using System;
using JingDeng.Core;
using NUnit.Framework;

namespace JingDeng.Core.Tests
{
    [TestFixture]
    public class FirefliesTests
    {
        private const float Dt = 1f / 60f;

        [TestCase("relic_a", false, 6, 39, 67, 2)]
        [TestCase("relic_b", true, 6, 39, 67, 2)]
        [TestCase("relic_bottom", false, 6, 37, 70, 2)]
        [TestCase("rock_a", false, 6, 48, 79, 1)]
        [TestCase("water_a", false, 6, 46, 82, 1)]
        public void 从出生点按键三连不需要攀梯(string layout, bool left, int jump1, int jump2, int jump3, int airJumps)
        {
            var trip = StartIn(layout);
            var player = Physics.CreatePlayer(trip.Room.Spawn);
            var touches = 0;
            for (var frame = 0; frame < 150 && touches < 3; frame++)
            {
                var pressJump = (frame >= jump1 && frame < jump2 - 5) ||
                    (frame >= jump2 && frame < jump3 - 5) ||
                    (frame >= jump3 && frame < jump3 + 30);
                Physics.Step(player, trip.Room, new PlayerInput { Left = left, Right = !left, Jump = pressJump }, Dt, 0);
                Assert.IsFalse(player.OnLadder);
                var hit = Fireflies.Step(trip, player, Dt);
                if (hit != 0) Assert.AreEqual(++touches, hit, "帧 " + frame);
            }

            Assert.AreEqual(3, touches, layout);
            Assert.AreEqual(airJumps, player.SparkJumpsUsed);
            Assert.IsTrue(player.SparkJump, "第三枚也蓄一次空跳");
            Assert.AreEqual(Tuning.OilStart, trip.Oil, "进房扣的一格油由三连补回");
        }

        [Test]
        public void 依序碰触_超时清进度与蓄跳_重新开始()
        {
            var trip = StartIn("relic_a");
            var route = Fireflies.Route(trip.Room);
            var player = Physics.CreatePlayer(trip.Room.Spawn);
            MoveTo(player, route[1]);
            Assert.AreEqual(0, Fireflies.Step(trip, player, Dt));
            Assert.IsFalse(player.SparkJump);

            MoveTo(player, route[0]);
            Assert.AreEqual(1, Fireflies.Step(trip, player, Dt));
            Assert.AreEqual(Fireflies.Window, trip.Room.SparkTime);
            Assert.IsTrue(player.SparkJump);
            Assert.AreEqual(0, Fireflies.Step(trip, player, 1f));
            Assert.AreEqual(3f, trip.Room.SparkTime);

            MoveTo(player, route[1]);
            Assert.AreEqual(2, Fireflies.Step(trip, player, Dt));
            Assert.AreEqual(Fireflies.Window, trip.Room.SparkTime);

            MoveTo(player, route[2]);
            Assert.AreEqual(-1, Fireflies.Step(trip, player, Fireflies.Window), "超时优先于触碰");
            Assert.AreEqual(0, trip.Room.SparkCount);
            Assert.AreEqual(0f, trip.Room.SparkTime);
            Assert.IsFalse(player.SparkJump);
            Assert.AreEqual(Tuning.OilStart - 1, trip.Oil);

            MoveTo(player, route[0]);
            Assert.AreEqual(1, Fireflies.Step(trip, player, Dt));
        }

        [Test]
        public void 完成后的同房奖励不会再触发_蓄跳仍可使用()
        {
            var trip = StartIn("relic_a");
            trip.Oil = 2;
            var route = Fireflies.Route(trip.Room);
            var player = Physics.CreatePlayer(trip.Room.Spawn);
            for (var i = 0; i < route.Count; i++)
            {
                MoveTo(player, route[i]);
                Assert.AreEqual(i + 1, Fireflies.Step(trip, player, Dt));
            }
            Assert.AreEqual(3, trip.Oil);
            Assert.IsTrue(player.SparkJump);
            Assert.AreEqual(0f, trip.Room.SparkTime);

            foreach (var spot in route)
            {
                MoveTo(player, spot);
                Assert.AreEqual(0, Fireflies.Step(trip, player, Fireflies.Window + 1f));
            }
            Assert.AreEqual(3, trip.Oil);
            Assert.AreEqual(3, trip.Room.SparkCount);
            Assert.IsTrue(player.SparkJump);
        }

        [Test]
        public void 蓄跳可留到下次起跳_地面土狼与梯跳优先()
        {
            var trip = StartIn("relic_a");
            var player = Physics.CreatePlayer(trip.Room.Spawn);
            player.SparkJump = true;
            Step(player, trip, false);
            Assert.IsTrue(player.OnGround);
            Assert.IsTrue(player.SparkJump);
            Step(player, trip, true);
            Assert.IsTrue(player.SparkJump);
            Assert.AreEqual(0, player.SparkJumpsUsed);
            Step(player, trip, false);
            Step(player, trip, true);
            Assert.IsFalse(player.SparkJump);
            Assert.AreEqual(1, player.SparkJumpsUsed);
            Assert.Less(player.Vy, -200f);

            var coyote = Physics.CreatePlayer(new GridPos(7, 11));
            coyote.Coyote = Tuning.CoyoteTime;
            coyote.SparkJump = true;
            Step(coyote, trip, true);
            Assert.IsTrue(coyote.SparkJump);
            Assert.AreEqual(0, coyote.SparkJumpsUsed);

            var ladder = Physics.CreatePlayer(new GridPos(4, 15));
            ladder.OnLadder = true;
            ladder.SparkJump = true;
            Step(ladder, trip, true);
            Assert.IsFalse(ladder.OnLadder);
            Assert.IsTrue(ladder.SparkJump);
            Assert.AreEqual(0, ladder.SparkJumpsUsed);
            Assert.Greater(ladder.Vy, -200f, "爬梯中按跳仍是普通梯跳");
        }

        [Test]
        public void 松开跳键会缩短空跳高度()
        {
            var trip = StartIn("relic_a");
            float Rise(int holdFrames)
            {
                var player = Physics.CreatePlayer(new GridPos(24, 8));
                player.SparkJump = true;
                var start = player.Y;
                var min = start;
                for (var frame = 0; frame < 30; frame++)
                {
                    Step(player, trip, frame < holdFrames);
                    min = Math.Min(min, player.Y);
                }
                Assert.AreEqual(1, player.SparkJumpsUsed);
                return (start - min) / Tuning.Tile;
            }

            var full = Rise(28);
            Assert.AreEqual(Tuning.JumpHeight, full, 0.02f);
            Assert.Less(Rise(3), full - 0.5f);
        }

        [TestCase(0)]
        [TestCase(3)]
        public void 提前或同帧按跳_触萤后下一物理帧消耗蓄跳(int framesBeforeTouch)
        {
            var trip = StartIn("relic_a");
            var player = Physics.CreatePlayer(new GridPos(25, 10));
            for (var frame = 0; frame < framesBeforeTouch; frame++)
            {
                Step(player, trip, true);
                Assert.AreEqual(0, Fireflies.Step(trip, player, Dt));
            }

            MoveTo(player, Fireflies.Route(trip.Room)[0]);
            Step(player, trip, true);
            Assert.AreEqual(0, player.SparkJumpsUsed);
            Assert.AreEqual(1, Fireflies.Step(trip, player, Dt));
            Assert.IsTrue(player.SparkJump);
            Step(player, trip, true);

            Assert.AreEqual(1, player.SparkJumpsUsed);
            Assert.IsFalse(player.SparkJump);
            Assert.Less(player.Vy, -200f);
        }

        [Test]
        public void 跳跃缓冲过期后长按不会自动消耗新蓄跳()
        {
            var trip = StartIn("relic_a");
            var player = Physics.CreatePlayer(new GridPos(25, 8));
            for (var frame = 0; frame < 12; frame++) Step(player, trip, true);
            Assert.AreEqual(0f, player.JumpBuffer);

            MoveTo(player, Fireflies.Route(trip.Room)[0]);
            Assert.AreEqual(1, Fireflies.Step(trip, player, Dt));
            Step(player, trip, true);
            Assert.IsTrue(player.SparkJump);
            Assert.AreEqual(0, player.SparkJumpsUsed);

            Step(player, trip, false);
            Step(player, trip, true);
            Assert.IsFalse(player.SparkJump);
            Assert.AreEqual(1, player.SparkJumpsUsed);
        }

        [Test]
        public void 灯芯房没有追萤路线()
        {
            var trip = StartIn("wick_a");
            var player = Physics.CreatePlayer(trip.Room.Spawn);
            Assert.IsEmpty(Fireflies.Route(trip.Room));
            Assert.IsEmpty(Fireflies.Route(null));
            Assert.AreEqual(0, Fireflies.Step(trip, player, Dt));
            Assert.IsFalse(player.SparkJump);
        }

        private static TripState StartIn(string layout)
        {
            var save = Save.CreateDefault();
            var trip = Trip.Start(save, 3);
            var room = Rooms.Build(new RoomSpec { LayoutId = layout }, new RoomContext { Rng = new Rng(3), Save = save });
            Trip.EnterRoom(trip, room);
            return trip;
        }

        private static void Step(PlayerBody player, TripState trip, bool jump)
        {
            Physics.Step(player, trip.Room, new PlayerInput { Jump = jump }, Dt, 0);
        }

        private static void MoveTo(PlayerBody player, GridPos spot)
        {
            player.X = (spot.Tx + 0.5f) * Tuning.Tile - player.W * 0.5f;
            player.Y = (spot.Ty + 0.5f) * Tuning.Tile - player.H * 0.5f;
        }
    }
}
