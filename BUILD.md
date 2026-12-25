# Сборка

Требуется Windows, .NET Framework 4.8 и компилятор C# (C# 5 или новее). Установщики Pulse Explorer и PulseTask включают исходник и собирают программу самостоятельно на Windows. Не запускайте BAT для просмотра исходников: откройте его в текстовом редакторе.

В каждой папке src есть код, манифест и конфигурация приложения. Для самостоятельной компиляции из соответствующей папки можно использовать csc.exe из .NET Framework с параметрами /langversion:5 /target:winexe /optimize+ /codepage:65001 /platform:x64, заменив на x86 для 32-битной системы.

- PulseTask: PulseTask.cs; ссылки System.Windows.Forms.dll, System.Drawing.dll, System.Data.dll, System.Xml.dll, System.ServiceProcess.dll; /win32icon:PulseTask.ico /win32manifest:app.manifest /out:PulseTask.exe.
- Pulse Explorer: все *.cs; ссылки System.Windows.Forms.dll, System.Drawing.dll, System.Core.dll; /win32icon:PulseExplorer.ico /win32manifest:app.manifest /out:PulseExplorer.exe.
- Horizon: Horizon.cs; ссылки System.Windows.Forms.dll, System.Drawing.dll, System.Core.dll и Microsoft.Web.WebView2.Core.dll / Microsoft.Web.WebView2.WinForms.dll из lib/net462 пакета Microsoft.Web.WebView2 версии 1.0.3856.49; /win32icon:Horizon.ico /win32manifest:app.manifest /out:Horizon.exe. Рядом с exe поместите обе DLL WebView2 и WebView2Loader.dll для выбранной архитектуры из runtimes/win-x64/native или runtimes/win-x86/native, а также Horizon.exe.config. Используйте поддерживаемый Microsoft Evergreen WebView2 Runtime.

Для всех приложений сохраняйте соответствующий *.exe.config рядом с exe. Входящие в поставку SDK-компоненты WebView2 распространяются согласно их отдельным лицензии и уведомлениям.
