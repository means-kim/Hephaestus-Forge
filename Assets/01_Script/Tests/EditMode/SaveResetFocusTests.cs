using System;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

public class SaveResetFocusTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestCase(true)]
    [TestCase(false)]
    public void ResetNeedsFreshPressAfterBothFocusAndResume(bool focusFirst)
    {
        var root = new GameObject("Reset");
        try
        {
            double now = 0;
            int calls = 0;
            var repository = new SaveResetRepository((rpc, run, version, payload) =>
            {
                calls++;
                return UniTask.FromResult(new RpcResponseDto<SaveResetDto>
                {
                    Success = true,
                    Result = new SaveResetDto { Reset = true }
                });
            });
            var actions = new SaveScreenUseCase(new SaveScreenManager(repository,
                new RequestStatusManager(), new RunVersion(), () => "session", () => true, () => now));
            var hold = root.AddComponent<SaveResetHoldView>();
            hold.Initialize(actions);
            var view = root.AddComponent<SaveScreenView>();
            typeof(SaveScreenView).GetField("_hold", Private).SetValue(view, hold);
            var down = typeof(SaveResetHoldView).GetMethod("OnPointerDown");
            var pointer = Activator.CreateInstance(down.GetParameters()[0].ParameterType, new object[] { null });
            void Press() => down.Invoke(hold, new[] { pointer });
            void Focus(bool value) => typeof(SaveScreenView).GetMethod("OnApplicationFocus", Private)
                .Invoke(view, new object[] { value });
            void Pause(bool value) => typeof(SaveScreenView).GetMethod("OnApplicationPause", Private)
                .Invoke(view, new object[] { value });

            actions.Warn();
            Press();
            Assert.AreEqual(SaveScreenState.Holding, actions.State);
            now = 2.9;
            Focus(false);
            Pause(true);
            if (focusFirst)
            {
                Focus(true);
            }
            else
            {
                Pause(false);
            }
            Press();
            Focus(true);
            Pause(false);
            now = 6;
            actions.TickAsync().GetAwaiter().GetResult();
            Assert.AreEqual(0, calls);
            Assert.AreEqual(SaveScreenState.Warning, actions.State);

            Press();
            now = 9;
            actions.TickAsync().GetAwaiter().GetResult();
            Assert.AreEqual(1, calls);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
