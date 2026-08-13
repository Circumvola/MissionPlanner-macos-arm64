using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using MissionPlanner.Utilities;

namespace MissionPlanner.Joystick
{
    /// <summary>
    /// macOS joystick backend via IOKit HID (GamePad / Joystick / MultiAxisController).
    /// </summary>
    public class JoystickMacOS : JoystickBase
    {
        const string IOKit = "/System/Library/Frameworks/IOKit.framework/IOKit";
        const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

        const int kIOHIDOptionsTypeNone = 0;
        const uint kHIDPage_GenericDesktop = 0x01;
        const uint kHIDUsage_GD_Joystick = 0x04;
        const uint kHIDUsage_GD_GamePad = 0x05;
        const uint kHIDUsage_GD_MultiAxisController = 0x08;
        const uint kHIDPage_Button = 0x09;

        const uint kIOHIDElementTypeInput_Misc = 1;
        const uint kIOHIDElementTypeInput_Button = 2;
        const uint kIOHIDElementTypeInput_Axis = 3;

        static readonly IntPtr kCFAllocatorDefault = IntPtr.Zero;
        static readonly IntPtr kCFTypeDictionaryKeyCallBacks;
        static readonly IntPtr kCFTypeDictionaryValueCallBacks;
        static readonly IntPtr kCFTypeArrayCallBacks;

        IntPtr _device = IntPtr.Zero;
        readonly List<IntPtr> _axisElements = new List<IntPtr>();
        readonly List<IntPtr> _buttonElements = new List<IntPtr>();
        readonly object _stateLock = new object();
        Dictionary<byte, ushort> _axis = new Dictionary<byte, ushort>();
        Dictionary<byte, bool> _button = new Dictionary<byte, bool>();
        string _acquiredName;

        static JoystickMacOS()
        {
            try
            {
                var cf = dlopen(CoreFoundation, 2); // RTLD_NOW
                kCFTypeDictionaryKeyCallBacks = dlsym(cf, "kCFTypeDictionaryKeyCallBacks");
                kCFTypeDictionaryValueCallBacks = dlsym(cf, "kCFTypeDictionaryValueCallBacks");
                kCFTypeArrayCallBacks = dlsym(cf, "kCFTypeArrayCallBacks");
            }
            catch (Exception ex)
            {
                log.Error(ex);
            }
        }

        public JoystickMacOS(Func<MAVLinkInterface> currentInterface) : base(currentInterface)
        {
        }

        public override void Dispose()
        {
            UnAcquireJoyStick();
        }

        public override bool AcquireJoystick(string name)
        {
            UnAcquireJoyStick();

            try
            {
                foreach (var dev in EnumerateDevices())
                {
                    var product = GetDeviceName(dev);
                    if (product != name)
                    {
                        CFRelease(dev);
                        continue;
                    }

                    if (IOHIDDeviceOpen(dev, kIOHIDOptionsTypeNone) != 0)
                    {
                        CFRelease(dev);
                        return false;
                    }

                    BuildElementLists(dev);
                    _device = dev;
                    _acquiredName = name;
                    PollState();
                    log.Info("JoystickMacOS acquired " + name);
                    return true;
                }
            }
            catch (Exception ex)
            {
                log.Error(ex);
            }

            return false;
        }

        public override void UnAcquireJoyStick()
        {
            if (_device != IntPtr.Zero)
            {
                try
                {
                    IOHIDDeviceClose(_device, kIOHIDOptionsTypeNone);
                }
                catch
                {
                }

                try
                {
                    CFRelease(_device);
                }
                catch
                {
                }

                _device = IntPtr.Zero;
            }

            _axisElements.Clear();
            _buttonElements.Clear();
            _acquiredName = null;
        }

        public override bool IsJoystickValid()
        {
            return _device != IntPtr.Zero;
        }

        public override int getNumberPOV()
        {
            return 0;
        }

        public override int getNumButtons()
        {
            return Math.Max(_buttonElements.Count, 1);
        }

        public override IMyJoystickState GetCurrentState()
        {
            PollState();
            lock (_stateLock)
            {
                return new LinuxJoystickState(
                    _axis.ToDictionary(a => a.Key, a => a.Value),
                    _button.ToDictionary(a => a.Key, a => a.Value));
            }
        }

        public new static IList<string> getDevices()
        {
            var list = new List<string>();
            try
            {
                foreach (var dev in EnumerateDevices())
                {
                    try
                    {
                        var name = GetDeviceName(dev);
                        if (!string.IsNullOrEmpty(name))
                            list.Add(name);
                    }
                    finally
                    {
                        CFRelease(dev);
                    }
                }
            }
            catch (Exception ex)
            {
                log.Error(ex);
            }

            return list.Distinct().ToList();
        }

        public new static JoystickBase getJoyStickByName(string name)
        {
            var js = new JoystickMacOS(() => null);
            if (js.AcquireJoystick(name))
                return js;
            js.Dispose();
            return null;
        }

        void BuildElementLists(IntPtr device)
        {
            _axisElements.Clear();
            _buttonElements.Clear();

            var elements = IOHIDDeviceCopyMatchingElements(device, IntPtr.Zero, kIOHIDOptionsTypeNone);
            if (elements == IntPtr.Zero)
                return;

            try
            {
                var count = CFArrayGetCount(elements);
                for (var i = 0; i < count; i++)
                {
                    var el = CFArrayGetValueAtIndex(elements, i);
                    var type = IOHIDElementGetType(el);
                    var usagePage = IOHIDElementGetUsagePage(el);
                    var usage = IOHIDElementGetUsage(el);

                    if (type == kIOHIDElementTypeInput_Button || usagePage == kHIDPage_Button)
                    {
                        _buttonElements.Add(el);
                    }
                    else if (type == kIOHIDElementTypeInput_Axis || type == kIOHIDElementTypeInput_Misc)
                    {
                        if (usagePage == kHIDPage_GenericDesktop && usage >= 0x30 && usage <= 0x38)
                            _axisElements.Add(el);
                    }
                }
            }
            finally
            {
                CFRelease(elements);
            }
        }

        void PollState()
        {
            if (_device == IntPtr.Zero)
                return;

            lock (_stateLock)
            {
                for (byte i = 0; i < _axisElements.Count && i < 128; i++)
                {
                    var el = _axisElements[i];
                    IntPtr valueRef;
                    if (IOHIDDeviceGetValue(_device, el, out valueRef) != 0 || valueRef == IntPtr.Zero)
                    {
                        if (!_axis.ContainsKey(i))
                            _axis[i] = 65535 / 2;
                        continue;
                    }

                    var logical = IOHIDValueGetIntegerValue(valueRef);
                    var min = IOHIDElementGetLogicalMin(el);
                    var max = IOHIDElementGetLogicalMax(el);
                    if (max <= min)
                        max = min + 1;
                    var scaled = (int) ((logical - min) * 65535L / (max - min));
                    if (scaled < 0) scaled = 0;
                    if (scaled > 65535) scaled = 65535;
                    _axis[i] = (ushort) scaled;
                }

                for (byte i = 0; i < _buttonElements.Count && i < 128; i++)
                {
                    var el = _buttonElements[i];
                    IntPtr valueRef;
                    if (IOHIDDeviceGetValue(_device, el, out valueRef) != 0 || valueRef == IntPtr.Zero)
                    {
                        if (!_button.ContainsKey(i))
                            _button[i] = false;
                        continue;
                    }

                    _button[i] = IOHIDValueGetIntegerValue(valueRef) != 0;
                }
            }
        }

        static List<IntPtr> EnumerateDevices()
        {
            var result = new List<IntPtr>();
            var mgr = IOHIDManagerCreate(kCFAllocatorDefault, kIOHIDOptionsTypeNone);
            if (mgr == IntPtr.Zero)
                return result;

            try
            {
                var matchers = CreateMatchingArray();
                if (matchers != IntPtr.Zero)
                {
                    IOHIDManagerSetDeviceMatchingMultiple(mgr, matchers);
                    CFRelease(matchers);
                }

                if (IOHIDManagerOpen(mgr, kIOHIDOptionsTypeNone) != 0)
                    return result;

                var set = IOHIDManagerCopyDevices(mgr);
                if (set == IntPtr.Zero)
                    return result;

                try
                {
                    var count = CFSetGetCount(set);
                    if (count <= 0)
                        return result;

                    var values = new IntPtr[count];
                    CFSetGetValues(set, values);
                    foreach (var dev in values)
                    {
                        if (dev != IntPtr.Zero)
                        {
                            CFRetain(dev);
                            result.Add(dev);
                        }
                    }
                }
                finally
                {
                    CFRelease(set);
                }
            }
            finally
            {
                IOHIDManagerClose(mgr, kIOHIDOptionsTypeNone);
                CFRelease(mgr);
            }

            return result;
        }

        static IntPtr CreateMatchingArray()
        {
            var items = new[]
            {
                CreateUsageMatchingDict(kHIDPage_GenericDesktop, kHIDUsage_GD_Joystick),
                CreateUsageMatchingDict(kHIDPage_GenericDesktop, kHIDUsage_GD_GamePad),
                CreateUsageMatchingDict(kHIDPage_GenericDesktop, kHIDUsage_GD_MultiAxisController),
            }.Where(p => p != IntPtr.Zero).ToArray();

            if (items.Length == 0)
                return IntPtr.Zero;

            var arr = CFArrayCreate(kCFAllocatorDefault, items, items.Length, kCFTypeArrayCallBacks);
            foreach (var item in items)
                CFRelease(item);
            return arr;
        }

        static IntPtr CreateUsageMatchingDict(uint usagePage, uint usage)
        {
            var pageKey = CFStringCreateWithCString(kCFAllocatorDefault, "DeviceUsagePage", 0x08000100);
            var usageKey = CFStringCreateWithCString(kCFAllocatorDefault, "DeviceUsage", 0x08000100);
            var pageNum = CFNumberCreate(kCFAllocatorDefault, 9 /*kCFNumberIntType*/, ref usagePage);
            var usageNum = CFNumberCreate(kCFAllocatorDefault, 9, ref usage);

            var keys = new[] {pageKey, usageKey};
            var values = new[] {pageNum, usageNum};
            var dict = CFDictionaryCreate(kCFAllocatorDefault, keys, values, 2,
                kCFTypeDictionaryKeyCallBacks, kCFTypeDictionaryValueCallBacks);

            CFRelease(pageKey);
            CFRelease(usageKey);
            CFRelease(pageNum);
            CFRelease(usageNum);
            return dict;
        }

        static string GetDeviceName(IntPtr device)
        {
            var key = CFStringCreateWithCString(kCFAllocatorDefault, "Product", 0x08000100);
            try
            {
                var prop = IOHIDDeviceGetProperty(device, key);
                if (prop == IntPtr.Zero)
                    return "HID Device";
                return CFStringToString(prop) ?? "HID Device";
            }
            finally
            {
                CFRelease(key);
            }
        }

        static string CFStringToString(IntPtr cfString)
        {
            if (cfString == IntPtr.Zero)
                return null;
            var len = (int) CFStringGetLength(cfString);
            if (len <= 0)
                return "";
            var buffer = new char[len];
            var range = new CFRange {location = 0, length = len};
            CFStringGetCharacters(cfString, range, buffer);
            return new string(buffer);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct CFRange
        {
            public long location;
            public long length;
        }

        [DllImport("/usr/lib/libSystem.dylib")]
        static extern IntPtr dlopen(string path, int mode);

        [DllImport("/usr/lib/libSystem.dylib")]
        static extern IntPtr dlsym(IntPtr handle, string symbol);

        [DllImport(IOKit)]
        static extern IntPtr IOHIDManagerCreate(IntPtr allocator, int options);

        [DllImport(IOKit)]
        static extern int IOHIDManagerOpen(IntPtr manager, int options);

        [DllImport(IOKit)]
        static extern int IOHIDManagerClose(IntPtr manager, int options);

        [DllImport(IOKit)]
        static extern void IOHIDManagerSetDeviceMatchingMultiple(IntPtr manager, IntPtr multiple);

        [DllImport(IOKit)]
        static extern IntPtr IOHIDManagerCopyDevices(IntPtr manager);

        [DllImport(IOKit)]
        static extern int IOHIDDeviceOpen(IntPtr device, int options);

        [DllImport(IOKit)]
        static extern int IOHIDDeviceClose(IntPtr device, int options);

        [DllImport(IOKit)]
        static extern IntPtr IOHIDDeviceGetProperty(IntPtr device, IntPtr key);

        [DllImport(IOKit)]
        static extern IntPtr IOHIDDeviceCopyMatchingElements(IntPtr device, IntPtr matching, int options);

        [DllImport(IOKit)]
        static extern int IOHIDDeviceGetValue(IntPtr device, IntPtr element, out IntPtr value);

        [DllImport(IOKit)]
        static extern uint IOHIDElementGetType(IntPtr element);

        [DllImport(IOKit)]
        static extern uint IOHIDElementGetUsagePage(IntPtr element);

        [DllImport(IOKit)]
        static extern uint IOHIDElementGetUsage(IntPtr element);

        [DllImport(IOKit)]
        static extern long IOHIDElementGetLogicalMin(IntPtr element);

        [DllImport(IOKit)]
        static extern long IOHIDElementGetLogicalMax(IntPtr element);

        [DllImport(IOKit)]
        static extern long IOHIDValueGetIntegerValue(IntPtr value);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFStringCreateWithCString(IntPtr alloc, string str, uint encoding);

        [DllImport(CoreFoundation)]
        static extern long CFStringGetLength(IntPtr theString);

        [DllImport(CoreFoundation)]
        static extern void CFStringGetCharacters(IntPtr theString, CFRange range, [Out] char[] buffer);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFNumberCreate(IntPtr allocator, int theType, ref uint valuePtr);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFDictionaryCreate(IntPtr allocator, IntPtr[] keys, IntPtr[] values, long numValues,
            IntPtr keyCallBacks, IntPtr valueCallBacks);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFArrayCreate(IntPtr allocator, IntPtr[] values, long numValues, IntPtr callBacks);

        [DllImport(CoreFoundation)]
        static extern long CFArrayGetCount(IntPtr theArray);

        [DllImport(CoreFoundation)]
        static extern IntPtr CFArrayGetValueAtIndex(IntPtr theArray, long idx);

        [DllImport(CoreFoundation)]
        static extern long CFSetGetCount(IntPtr theSet);

        [DllImport(CoreFoundation)]
        static extern void CFSetGetValues(IntPtr theSet, IntPtr[] values);

        [DllImport(CoreFoundation)]
        static extern void CFRetain(IntPtr cf);

        [DllImport(CoreFoundation)]
        static extern void CFRelease(IntPtr cf);
    }
}
