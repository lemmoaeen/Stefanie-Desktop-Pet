using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Interop;
using Microsoft.Win32;
using IOPath = System.IO.Path;

namespace KeyboardPet
{
    public static class Program
    {
        private const string SingleInstanceMutexName = @"Local\StefanieDesktopPet.SingleInstance";
        private const string ActivationEventName = @"Local\StefanieDesktopPet.Activate";

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            Mutex instanceMutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
            if (!createdNew)
            {
                SignalExistingInstance();
                instanceMutex.Dispose();
                return;
            }

            DesktopPetFriends.PetLog.Initialize("Stefanie");
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                DesktopPetFriends.PetLog.WriteException(
                    "未处理的后台异常", e.ExceptionObject as Exception);
            };

            bool eventCreated;
            EventWaitHandle activationEvent = new EventWaitHandle(
                false,
                EventResetMode.AutoReset,
                ActivationEventName,
                out eventCreated);
            bool shuttingDown = false;
            Thread activationThread = null;

            try
            {
                Application app = new Application();
                app.DispatcherUnhandledException += delegate(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                {
                    DesktopPetFriends.PetLog.WriteException("未处理的界面异常", e.Exception);
                };
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                PetWindow window = new PetWindow();

                activationThread = new Thread(delegate()
                {
                    while (true)
                    {
                        activationEvent.WaitOne();
                        if (shuttingDown)
                            return;
                        window.Dispatcher.BeginInvoke(
                            DispatcherPriority.Send,
                            new Action(window.ActivateFromSecondaryInstance));
                    }
                });
                activationThread.IsBackground = true;
                activationThread.Name = "Stefanie activation listener";
                activationThread.Start();

                app.Run(window);
            }
            finally
            {
                shuttingDown = true;
                activationEvent.Set();
                if (activationThread != null)
                    activationThread.Join(500);
                activationEvent.Dispose();
                instanceMutex.ReleaseMutex();
                instanceMutex.Dispose();
            }
        }

        private static void SignalExistingInstance()
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    using (EventWaitHandle activationEvent =
                        EventWaitHandle.OpenExisting(ActivationEventName))
                    {
                        activationEvent.Set();
                        return;
                    }
                }
                catch (WaitHandleCannotBeOpenedException)
                {
                    Thread.Sleep(50);
                }
            }
        }
    }
}
