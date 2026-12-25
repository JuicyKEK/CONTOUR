namespace AZE.AdvancedFirstPerson
{
    /// <summary>
    /// Игрок катит объект (IPlayerPush): идёт только туда, куда ведёт объект, - без бега, прыжка, приседа и рывка.
    /// </summary>
    public class PlayerPushState : PlayerBaseState
    {
        public PlayerPushState(PlayerMovementStateMachine ctx, PlayerStateFactory factory) : base(ctx, factory) { }

        public override void EnterState()
        {
            ctx.TargetHeight = ctx.GetStandingHeight();
        }

        public override void UpdateState()
        {
            CheckSwitchStates();
            ctx.HandleGravity();
            ctx.HandlePush();
        }

        public override void ExitState()
        {
            ctx.StopPush();

            // Нажатое, пока катил, потом не срабатывает.
            ctx.InputHandler.ResetCrouch();
            ctx.InputHandler.UseDodge();
            ctx.JumpBufferCounter = 0f;
        }

        public override void CheckSwitchStates()
        {
            // Движение запрещено (игрока схватили, катсцена) - остановка без курсора мыши.
            if (!ctx.IsCanMove)
            {
                ctx.SwitchState(factory.Stop);
                return;
            }

            if (ctx.IsUseMouse)
            {
                ctx.SwitchState(factory.Mouse);
            }
        }

        public override void InitializeSubState() { }
    }
}
