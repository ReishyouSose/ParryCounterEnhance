using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;

namespace ParryCounterEnhance
{
    [BepInPlugin(Guid, Name, Version)]
    [HarmonyPatch]
    public class ParryCounterEnhance : BaseUnityPlugin
    {
        public const string Name = "ParryCounterEnhance";
        public const string Guid = "Reits." + Name;
        public const string Version = "1.0.2";
        public static ConfigEntry<bool> AirMultipleCounter;
        public static ConfigEntry<bool> FallWhenCounterAtAir;
        public static ConfigEntry<bool> JumpOrDashBreakCounter;
        public static ConfigEntry<bool> EnterCounterPrepareEarler;
        public void Awake()
        {
            new Harmony(Guid).PatchAll();
            var section = "General";
            AirMultipleCounter = Config.Bind(section, nameof(AirMultipleCounter), true, "Allow Parry Counter in air");
            FallWhenCounterAtAir = Config.Bind(section, nameof(FallWhenCounterAtAir), true, "Apply normal gravity after an aerial Parry Counter instead of being launched upward");
            JumpOrDashBreakCounter = Config.Bind(section, nameof(JumpOrDashBreakCounter), true, "Cancel Parry Counter recovery frames with jump or dash");
            EnterCounterPrepareEarler = Config.Bind(section, nameof(EnterCounterPrepareEarler), true, "Enter Parry Counter prepara state earlier during various animation recovery frames");
        }

        [HarmonyPatch(typeof(ParryCounterDefenseState), nameof(ParryCounterDefenseState.Parried)), HarmonyTranspiler]
        private static List<CodeInstruction> ImmuneLiftYForce(IEnumerable<CodeInstruction> codes)
        {
            var list = codes.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                var code = list[i];
                if (code.opcode != OpCodes.Ldc_I4_S)
                    continue;
                if (!int.TryParse(code.operand.ToString(), out int value) || value != (int)PlayerStateType.Parried)
                    continue;
                list.Insert(i + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ParryCounterEnhance), nameof(AllowAirCounter))));
                break;
            }
            return list;
        }

        [HarmonyPatch(typeof(ParryCounterDefenseState), nameof(ParryCounterDefenseState.OnStateUpdate)), HarmonyPostfix]
        private static void CanMove(Player ___player)
        {
            if (!JumpOrDashBreakCounter.Value)
                return;
            if (___player.DodgeCheck())
                return;
            if (___player.JumpCheck())
                return;
        }

        [HarmonyPatch(typeof(ParryCounterDefenseState), nameof(ParryCounterDefenseState.AnimationEvent)), HarmonyPostfix]
        private static void FastCounterAtCounteDefense(PlayerAnimationEventTag tag, Player ___player)
        {
            if (!EnterCounterPrepareEarler.Value)
                return;
            switch (tag)
            {
                case PlayerAnimationEventTag.CanMove:
                    SimpleCounterCheck(___player);
                    break;
            }
        }

        [HarmonyPatch(typeof(PlayerCounterAttackState), nameof(PlayerCounterAttackState.OnStateUpdate)), HarmonyPostfix]
        private static void OnStateUpdate(Player ___player, bool ___canMove)
        {
            if (___canMove)
            {
                if (!EnterCounterPrepareEarler.Value)
                    return;
                ___player.ParryCounterCheck();
            }
            else
            {
                if (!FallWhenCounterAtAir.Value)
                    return;
                ___player.Fall();
            }
        }

        [HarmonyPatch(typeof(PlayerParriedState), nameof(PlayerParriedState.AnimationEvent)), HarmonyPostfix]
        public static void FastCounterAtParried(PlayerAnimationEventTag tag, Player ___player)
        {
            if (!EnterCounterPrepareEarler.Value)
                return;
            switch (tag)
            {
                case PlayerAnimationEventTag.CanMove:
                case PlayerAnimationEventTag.Done:
                    SimpleCounterCheck(___player);
                    break;

            }
        }

        [HarmonyPatch(typeof(PlayerCounterAttackState), nameof(PlayerCounterAttackState.AnimationEvent)), HarmonyPostfix]
        public static void FastCounterAtCounterAttack(PlayerAnimationEventTag tag, Player ___player)
        {
            if (!EnterCounterPrepareEarler.Value)
                return;
            switch (tag)
            {
                /*case PlayerAnimationEventTag.CanMove:
                    p.parryIsPressCondition.ResetTrueTime();
                    break;*/
                case PlayerAnimationEventTag.Done:
                    SimpleCounterCheck(___player);
                    break;

            }
        }

        private static bool SimpleCounterCheck(Player p)
        {
            if (p.IsAirBorne)
                return false;
            var t = p.parryIsPressCondition.TrueTimer;
            if (p.actions.Parry.IsPressed && t > 0.33333f && t < 1.4f)
            {
                p.ChangeState(PlayerStateType.ParryCounter);
                return true;
            }
            return false;
        }

        private static PlayerStateType AllowAirCounter(int state)
        {
            return AirMultipleCounter.Value ? PlayerStateType.ParryCounterAttack : (PlayerStateType)state;
        }
    }
}
