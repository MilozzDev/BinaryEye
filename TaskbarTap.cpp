#define WIN32_LEAN_AND_MEAN
#define NOMINMAX

#include <windows.h>
#include <ocidl.h>
#include <xamlom.h>
#include <roapi.h>
#include <winstring.h>
#include <windows.foundation.h>
#include <windows.ui.h>
#include <windows.ui.core.h>
#include <windows.ui.xaml.h>
#include <windows.ui.xaml.controls.h>
#include <windows.ui.xaml.input.h>
#include <windows.ui.xaml.media.h>
#include <windows.ui.xaml.media.animation.h>
#include <windows.ui.xaml.shapes.h>
#include <wrl/client.h>
#include <wrl/implements.h>
#include <wrl/event.h>

#include <algorithm>
#include <atomic>
#include <cstdint>
#include <cstring>
#include <memory>
#include <mutex>
#include <string>
#include <unordered_map>
#include <utility>
#include <vector>

using namespace Microsoft::WRL;

static const GUID CLSID_BinaryEyeTaskbarTap =
{ 0x7a4e91c2, 0x3d58, 0x4b8f, { 0x9a, 0x21, 0x6c, 0x8e, 0x4f, 0x02, 0xb1, 0x16 } };

static const wchar_t* SHARED_MEM_NAME = L"Local\\BinaryEye_TaskbarTap_State_v17";
static const wchar_t* WAKE_EVENT_NAME = L"Local\\BinaryEye_TaskbarTap_Wake_v17";
static const uint32_t STATE_MAGIC = 0x42455450u;
static const uint32_t STATE_VERSION = 3u;
static const char* kTapAuthorSig = "BinaryEye.TaskbarTap::M!lozz";
static volatile const char* g_tapAuthorSigRef = nullptr;

#pragma pack(push, 4)
struct TaskbarTapSharedState
{
    uint32_t Magic;
    uint32_t Version;
    uint32_t Sequence;
    uint32_t HideBackgroundFill;
    uint32_t HideBackgroundStroke;
    uint32_t OwnerPid;
    uint32_t ShutdownRequested;
    uint32_t TapAliveCounter;
    uint32_t TrackedFillCount;
    uint32_t TrackedStrokeCount;
    uint32_t MacOsDockEnabled;
    uint32_t MacOsAnimEnabled;
    uint32_t DockCornerRadius;
    uint32_t DockBottomMargin;
    uint32_t BgTintArgb;
    uint32_t BgOpacityPct;
};
#pragma pack(pop)

namespace WinRtDyn
{
    using PfnWindowsCreateStringReference = HRESULT(WINAPI*)(PCWSTR, UINT32, HSTRING_HEADER*, HSTRING*);
    using PfnWindowsGetStringRawBuffer = PCWSTR(WINAPI*)(HSTRING, UINT32*);
    using PfnWindowsDeleteString = HRESULT(WINAPI*)(HSTRING);
    using PfnRoActivateInstance = HRESULT(WINAPI*)(HSTRING, IInspectable**);
    using PfnRoGetActivationFactory = HRESULT(WINAPI*)(HSTRING, REFIID, void**);

    struct ApiTable
    {
        PfnWindowsCreateStringReference CreateStringRef = nullptr;
        PfnWindowsGetStringRawBuffer GetStringRawBuffer = nullptr;
        PfnWindowsDeleteString DeleteString = nullptr;
        PfnRoActivateInstance ActivateInstance = nullptr;
        PfnRoGetActivationFactory GetActivationFactory = nullptr;
        bool Loaded = false;
    };

    static ApiTable& GetApi()
    {
        static ApiTable api;
        static std::once_flag flag;
        std::call_once(flag, []()
        {
            HMODULE hCombase = GetModuleHandleW(L"combase.dll");
            if (!hCombase)
            {
                hCombase = LoadLibraryW(L"combase.dll");
            }
            if (hCombase)
            {
                api.CreateStringRef = reinterpret_cast<PfnWindowsCreateStringReference>(
                    GetProcAddress(hCombase, "WindowsCreateStringReference"));
                api.GetStringRawBuffer = reinterpret_cast<PfnWindowsGetStringRawBuffer>(
                    GetProcAddress(hCombase, "WindowsGetStringRawBuffer"));
                api.DeleteString = reinterpret_cast<PfnWindowsDeleteString>(
                    GetProcAddress(hCombase, "WindowsDeleteString"));
                api.ActivateInstance = reinterpret_cast<PfnRoActivateInstance>(
                    GetProcAddress(hCombase, "RoActivateInstance"));
                api.GetActivationFactory = reinterpret_cast<PfnRoGetActivationFactory>(
                    GetProcAddress(hCombase, "RoGetActivationFactory"));
                api.Loaded = (
                    api.CreateStringRef &&
                    api.GetStringRawBuffer &&
                    api.DeleteString &&
                    api.ActivateInstance &&
                    api.GetActivationFactory);
            }
        });
        return api;
    }

    static HRESULT MakeHStringRef(const wchar_t* str, HSTRING_HEADER* header, HSTRING* out)
    {
        if (!str || !header || !out) return E_INVALIDARG;
        ApiTable& api = GetApi();
        if (!api.Loaded) return E_FAIL;
        UINT32 len = static_cast<UINT32>(wcslen(str));
        return api.CreateStringRef(str, len, header, out);
    }

    static HRESULT WinRtActivateInstance(const wchar_t* className, IInspectable** out)
    {
        if (!className || !out) return E_INVALIDARG;
        *out = nullptr;
        ApiTable& api = GetApi();
        if (!api.Loaded) return E_FAIL;
        HSTRING_HEADER header{};
        HSTRING hs = nullptr;
        HRESULT hr = api.CreateStringRef(className, static_cast<UINT32>(wcslen(className)), &header, &hs);
        if (FAILED(hr)) return hr;
        return api.ActivateInstance(hs, out);
    }

    static HRESULT WinRtGetActivationFactory(const wchar_t* className, REFIID iid, void** out)
    {
        if (!className || !out) return E_INVALIDARG;
        *out = nullptr;
        ApiTable& api = GetApi();
        if (!api.Loaded) return E_FAIL;
        HSTRING_HEADER header{};
        HSTRING hs = nullptr;
        HRESULT hr = api.CreateStringRef(className, static_cast<UINT32>(wcslen(className)), &header, &hs);
        if (FAILED(hr)) return hr;
        return api.GetActivationFactory(hs, iid, out);
    }

    static HRESULT CreateSolidBrush(BYTE a, BYTE r, BYTE g, BYTE b, ABI::Windows::UI::Xaml::Media::IBrush** outBrush)
    {
        if (!outBrush) return E_INVALIDARG;
        *outBrush = nullptr;

        ComPtr<ABI::Windows::UI::Xaml::Media::ISolidColorBrushFactory> factory;
        HRESULT hr = WinRtGetActivationFactory(
            L"Windows.UI.Xaml.Media.SolidColorBrush",
            IID_PPV_ARGS(&factory));
        if (FAILED(hr) || !factory) return hr;

        ABI::Windows::UI::Color color{ a, r, g, b };
        ComPtr<ABI::Windows::UI::Xaml::Media::ISolidColorBrush> brush;
        hr = factory->CreateInstanceWithColor(color, &brush);
        if (FAILED(hr) || !brush) return hr;

        return brush.CopyTo(outBrush);
    }

    static HRESULT CreateDoubleRef(double value, ABI::Windows::Foundation::IReference<double>** outRef)
    {
        if (!outRef) return E_INVALIDARG;
        *outRef = nullptr;

        ComPtr<ABI::Windows::Foundation::IPropertyValueStatics> pvStatics;
        HRESULT hr = WinRtGetActivationFactory(
            L"Windows.Foundation.PropertyValue",
            IID_PPV_ARGS(&pvStatics));
        if (FAILED(hr) || !pvStatics) return hr;

        ComPtr<IInspectable> boxed;
        hr = pvStatics->CreateDouble(value, &boxed);
        if (FAILED(hr) || !boxed) return hr;

        return boxed.CopyTo(outRef);
    }

    static std::wstring GetFrameworkElementName(ABI::Windows::UI::Xaml::IFrameworkElement* fe)
    {
        if (!fe) return std::wstring();
        ApiTable& api = GetApi();
        if (!api.Loaded) return std::wstring();

        HSTRING hs = nullptr;
        if (FAILED(fe->get_Name(&hs)) || !hs) return std::wstring();

        UINT32 len = 0;
        PCWSTR raw = api.GetStringRawBuffer(hs, &len);
        std::wstring result = (raw && len > 0) ? std::wstring(raw, len) : std::wstring();
        api.DeleteString(hs);
        return result;
    }

    static int32_t GetVisualChildrenCount(ABI::Windows::UI::Xaml::IDependencyObject* parent)
    {
        if (!parent) return 0;

        ComPtr<ABI::Windows::UI::Xaml::Media::IVisualTreeHelperStatics> vth;
        if (FAILED(WinRtGetActivationFactory(
                L"Windows.UI.Xaml.Media.VisualTreeHelper",
                IID_PPV_ARGS(&vth))) || !vth)
        {
            return 0;
        }

        INT32 count = 0;
        if (FAILED(vth->GetChildrenCount(parent, &count)) || count < 0)
        {
            return 0;
        }
        return count;
    }

    static HRESULT GetVisualChild(
        ABI::Windows::UI::Xaml::IDependencyObject* parent,
        int32_t index,
        ABI::Windows::UI::Xaml::IDependencyObject** outChild)
    {
        if (!parent || !outChild || index < 0) return E_INVALIDARG;
        *outChild = nullptr;

        ComPtr<ABI::Windows::UI::Xaml::Media::IVisualTreeHelperStatics> vth;
        HRESULT hr = WinRtGetActivationFactory(
            L"Windows.UI.Xaml.Media.VisualTreeHelper",
            IID_PPV_ARGS(&vth));
        if (FAILED(hr) || !vth) return hr;

        return vth->GetChild(parent, index, outChild);
    }
}

enum class TargetKind : uint8_t
{
    Fill = 0,
    Stroke = 1
};

struct VisualStyleParams
{
    bool HideFill = false;
    bool HideStroke = false;
    bool RestoreOriginal = false;
    uint32_t BgTintArgb = 0;
    uint32_t BgOpacityPct = 100;
};

struct OriginalElementState
{
    bool Saved = false;
    bool GeometryModified = false;
    bool BgModified = false;
    bool HitTestModified = false;
    boolean OrigIsHitTestVisible = TRUE;
    double OrigOpacity = 1.0;
    ABI::Windows::UI::Xaml::Thickness OrigMargin{};
    ABI::Windows::UI::Xaml::CornerRadius OrigCornerRadius{};
    ABI::Windows::UI::Xaml::Thickness OrigBorderThickness{};
    double OrigRadiusX = 0.0;
    double OrigRadiusY = 0.0;
    double OrigStrokeThickness = 0.0;
    ComPtr<ABI::Windows::UI::Xaml::Media::IBrush> OrigFill;
    ComPtr<ABI::Windows::UI::Xaml::Media::IBrush> OrigStroke;
    ComPtr<ABI::Windows::UI::Xaml::Media::IBrush> OrigBackground;
    ComPtr<ABI::Windows::UI::Xaml::Media::IBrush> OrigBorderBrush;
};

struct TrackedElement
{
    InstanceHandle Handle = 0;
    TargetKind Kind = TargetKind::Fill;
    ComPtr<ABI::Windows::UI::Core::ICoreDispatcher> Dispatcher;
    std::shared_ptr<OriginalElementState> Orig;
};

struct ButtonHookState
{
    bool Hooked = false;
    EventRegistrationToken EnteredToken{};
    EventRegistrationToken ExitedToken{};
};

struct TrackedButton
{
    InstanceHandle Handle = 0;
    ComPtr<ABI::Windows::UI::Core::ICoreDispatcher> Dispatcher;
    std::shared_ptr<ButtonHookState> HookState;
};

struct NodeMeta
{
    InstanceHandle Parent = 0;
    std::wstring Name;
    std::wstring Type;
};

static std::atomic<long> g_dllRefCount{ 0 };

static bool IsProcessStillAlive(uint32_t pid)
{
    if (pid == 0) return false;
    HANDLE hProc = OpenProcess(SYNCHRONIZE, FALSE, pid);
    if (!hProc)
    {
        return GetLastError() == ERROR_ACCESS_DENIED;
    }
    DWORD waitRes = WaitForSingleObject(hProc, 0);
    CloseHandle(hProc);
    return waitRes == WAIT_TIMEOUT;
}

static uint32_t ClampU32(uint32_t val, uint32_t minVal, uint32_t maxVal)
{
    if (val < minVal) return minVal;
    if (val > maxVal) return maxVal;
    return val;
}

static bool IsExcludedHoverNodeName(const std::wstring& name)
{
    return (name.find(L"Popup") != std::wstring::npos ||
            name.find(L"Flyout") != std::wstring::npos ||
            name.find(L"ToolTip") != std::wstring::npos ||
            name.find(L"Preview") != std::wstring::npos);
}

static bool ResolveHoverTargetElement(
    IInspectable* btnInsp,
    ComPtr<ABI::Windows::UI::Xaml::IUIElement>& outUi)
{
    outUi.Reset();
    if (!btnInsp) return false;

    ComPtr<ABI::Windows::UI::Xaml::IUIElement> rootUi;
    btnInsp->QueryInterface(IID_PPV_ARGS(&rootUi));

    ComPtr<ABI::Windows::UI::Xaml::IDependencyObject> rootDep;
    if (SUCCEEDED(btnInsp->QueryInterface(IID_PPV_ARGS(&rootDep))) && rootDep)
    {
        struct BfsItem
        {
            ComPtr<ABI::Windows::UI::Xaml::IDependencyObject> Obj;
            int Depth = 0;
        };

        std::vector<BfsItem> queue;
        queue.reserve(40);
        queue.push_back(BfsItem{ rootDep, 0 });

        ComPtr<ABI::Windows::UI::Xaml::IUIElement> imageFallback;
        int visited = 0;

        for (size_t idx = 0; idx < queue.size() && visited < 40; ++idx)
        {
            BfsItem cur = queue[idx];
            ++visited;

            if (cur.Depth > 0 && cur.Obj)
            {
                ComPtr<ABI::Windows::UI::Xaml::IFrameworkElement> fe;
                std::wstring feName;
                double aw = 0.0;
                if (SUCCEEDED(cur.Obj.As(&fe)) && fe)
                {
                    feName = WinRtDyn::GetFrameworkElementName(fe.Get());
                    if (!feName.empty() && IsExcludedHoverNodeName(feName))
                    {
                        continue;
                    }
                    fe->get_ActualWidth(&aw);
                }

                if (aw > 0.0)
                {
                    if (feName == L"Icon" ||
                        feName == L"IconPanel" ||
                        feName == L"SearchButtonIcon" ||
                        feName == L"ExperienceToggleButtonIcon")
                    {
                        if (SUCCEEDED(cur.Obj.As(&outUi)) && outUi)
                        {
                            return true;
                        }
                    }

                    if (!imageFallback)
                    {
                        ComPtr<ABI::Windows::UI::Xaml::Controls::IImage> img;
                        if (SUCCEEDED(cur.Obj.As(&img)) && img)
                        {
                            cur.Obj.As(&imageFallback);
                        }
                    }
                }
            }

            if (cur.Depth >= 6 || !cur.Obj) continue;

            int32_t childCount = WinRtDyn::GetVisualChildrenCount(cur.Obj.Get());
            for (int32_t c = 0; c < childCount && static_cast<int>(queue.size()) < 40; ++c)
            {
                ComPtr<ABI::Windows::UI::Xaml::IDependencyObject> child;
                if (SUCCEEDED(WinRtDyn::GetVisualChild(cur.Obj.Get(), c, &child)) && child)
                {
                    queue.push_back(BfsItem{ child, cur.Depth + 1 });
                }
            }
        }

        if (imageFallback)
        {
            outUi = imageFallback;
            return true;
        }
    }

    if (rootUi)
    {
        outUi = rootUi;
        return true;
    }
    return false;
}

static void AnimateButtonHoverOnUiThread(IInspectable* insp, bool hovered)
{
    if (!insp) return;

    ComPtr<ABI::Windows::UI::Xaml::IUIElement> uiElem;
    if (!ResolveHoverTargetElement(insp, uiElem) || !uiElem) return;

    ABI::Windows::Foundation::Point origin{ 0.5f, 1.0f };
    uiElem->put_RenderTransformOrigin(origin);

    ComPtr<ABI::Windows::UI::Xaml::Media::ITransform> curTransform;
    uiElem->get_RenderTransform(&curTransform);

    ComPtr<ABI::Windows::UI::Xaml::Media::ICompositeTransform> comp;
    if (curTransform)
    {
        curTransform.As(&comp);
    }
    if (!comp)
    {
        ComPtr<IInspectable> newCtInsp;
        if (SUCCEEDED(WinRtDyn::WinRtActivateInstance(L"Windows.UI.Xaml.Media.CompositeTransform", &newCtInsp)) && newCtInsp)
        {
            if (SUCCEEDED(newCtInsp.As(&comp)) && comp)
            {
                ComPtr<ABI::Windows::UI::Xaml::Media::ITransform> newTx;
                if (SUCCEEDED(comp.As(&newTx)) && newTx)
                {
                    uiElem->put_RenderTransform(newTx.Get());
                }
            }
        }
    }
    if (!comp) return;

    const double targetScale = hovered ? 1.24 : 1.0;
    const double targetY = hovered ? -4.0 : 0.0;
    const int64_t durationMs = hovered ? 140 : 180;

    bool storyboardOk = false;
    ComPtr<ABI::Windows::UI::Xaml::IDependencyObject> targetDep;
    ComPtr<ABI::Windows::UI::Xaml::Media::Animation::IStoryboardStatics> sbStatics;
    ComPtr<IInspectable> sbInsp;
    ComPtr<ABI::Windows::UI::Xaml::Media::Animation::IStoryboard> sb;
    ComPtr<ABI::Windows::Foundation::Collections::IVector<ABI::Windows::UI::Xaml::Media::Animation::Timeline*>> children;

    if (SUCCEEDED(comp.As(&targetDep)) && targetDep &&
        SUCCEEDED(WinRtDyn::WinRtGetActivationFactory(L"Windows.UI.Xaml.Media.Animation.Storyboard", IID_PPV_ARGS(&sbStatics))) && sbStatics &&
        SUCCEEDED(WinRtDyn::WinRtActivateInstance(L"Windows.UI.Xaml.Media.Animation.Storyboard", &sbInsp)) && sbInsp &&
        SUCCEEDED(sbInsp.As(&sb)) && sb &&
        SUCCEEDED(sb->get_Children(&children)) && children)
    {
        ABI::Windows::UI::Xaml::Duration dur{};
        dur.TimeSpan.Duration = durationMs * 10000LL;
        dur.Type = ABI::Windows::UI::Xaml::DurationType_TimeSpan;

        auto addAnim = [&](const wchar_t* propName, double toVal) -> bool
        {
            ComPtr<IInspectable> animInsp;
            ComPtr<ABI::Windows::UI::Xaml::Media::Animation::IDoubleAnimation> anim;
            ComPtr<ABI::Windows::UI::Xaml::Media::Animation::ITimeline> timeline;
            ComPtr<ABI::Windows::Foundation::IReference<double>> toRef;

            if (FAILED(WinRtDyn::WinRtActivateInstance(L"Windows.UI.Xaml.Media.Animation.DoubleAnimation", &animInsp)) || !animInsp)
                return false;
            if (FAILED(animInsp.As(&anim)) || !anim) return false;
            if (FAILED(animInsp.As(&timeline)) || !timeline) return false;
            if (FAILED(WinRtDyn::CreateDoubleRef(toVal, &toRef)) || !toRef) return false;

            anim->put_To(toRef.Get());
            timeline->put_Duration(dur);

            ComPtr<IInspectable> easeInsp;
            ComPtr<ABI::Windows::UI::Xaml::Media::Animation::IEasingFunctionBase> easeBase;
            if (SUCCEEDED(WinRtDyn::WinRtActivateInstance(L"Windows.UI.Xaml.Media.Animation.CubicEase", &easeInsp)) && easeInsp &&
                SUCCEEDED(easeInsp.As(&easeBase)) && easeBase)
            {
                easeBase->put_EasingMode(ABI::Windows::UI::Xaml::Media::Animation::EasingMode_EaseOut);
                anim->put_EasingFunction(easeBase.Get());
            }

            if (FAILED(sbStatics->SetTarget(timeline.Get(), targetDep.Get()))) return false;

            HSTRING_HEADER hdr{};
            HSTRING hsProp = nullptr;
            if (FAILED(WinRtDyn::MakeHStringRef(propName, &hdr, &hsProp))) return false;
            if (FAILED(sbStatics->SetTargetProperty(timeline.Get(), hsProp))) return false;

            return SUCCEEDED(children->Append(timeline.Get()));
        };

        if (addAnim(L"ScaleX", targetScale) &&
            addAnim(L"ScaleY", targetScale) &&
            addAnim(L"TranslateY", targetY))
        {
            if (SUCCEEDED(sb->Begin()))
            {
                storyboardOk = true;
            }
        }
    }

    if (!storyboardOk)
    {
        comp->put_ScaleX(targetScale);
        comp->put_ScaleY(targetScale);
        comp->put_TranslateY(targetY);
    }
}

static void ApplyVisualStateOnUiThread(
    IInspectable* insp,
    TargetKind kind,
    const VisualStyleParams& params,
    const std::shared_ptr<OriginalElementState>& orig)
{
    if (!insp) return;

    ComPtr<ABI::Windows::UI::Xaml::IUIElement> uiElem;
    ComPtr<ABI::Windows::UI::Xaml::IFrameworkElement> fe;
    ComPtr<ABI::Windows::UI::Xaml::Shapes::IRectangle> rect;
    ComPtr<ABI::Windows::UI::Xaml::Shapes::IShape> shape;
    ComPtr<ABI::Windows::UI::Xaml::Controls::IBorder> border;

    if (FAILED(insp->QueryInterface(IID_PPV_ARGS(&uiElem)))) uiElem.Reset();
    if (FAILED(insp->QueryInterface(IID_PPV_ARGS(&fe)))) fe.Reset();
    if (FAILED(insp->QueryInterface(IID_PPV_ARGS(&rect)))) rect.Reset();
    if (FAILED(insp->QueryInterface(IID_PPV_ARGS(&shape)))) shape.Reset();
    if (FAILED(insp->QueryInterface(IID_PPV_ARGS(&border)))) border.Reset();

    if (orig && !orig->Saved)
    {
        if (uiElem)
        {
            double op = 1.0;
            if (SUCCEEDED(uiElem->get_Opacity(&op))) orig->OrigOpacity = op;
            boolean htv = TRUE;
            if (SUCCEEDED(uiElem->get_IsHitTestVisible(&htv))) orig->OrigIsHitTestVisible = htv;
        }
        if (fe)
        {
            ABI::Windows::UI::Xaml::Thickness m{};
            if (SUCCEEDED(fe->get_Margin(&m))) orig->OrigMargin = m;
        }
        if (rect)
        {
            double rx = 0.0, ry = 0.0;
            if (SUCCEEDED(rect->get_RadiusX(&rx))) orig->OrigRadiusX = rx;
            if (SUCCEEDED(rect->get_RadiusY(&ry))) orig->OrigRadiusY = ry;
        }
        if (shape)
        {
            shape->get_Fill(&orig->OrigFill);
            shape->get_Stroke(&orig->OrigStroke);
            double st = 0.0;
            if (SUCCEEDED(shape->get_StrokeThickness(&st))) orig->OrigStrokeThickness = st;
        }
        if (border)
        {
            ABI::Windows::UI::Xaml::CornerRadius cr{};
            if (SUCCEEDED(border->get_CornerRadius(&cr))) orig->OrigCornerRadius = cr;
            border->get_Background(&orig->OrigBackground);
            border->get_BorderBrush(&orig->OrigBorderBrush);
            ABI::Windows::UI::Xaml::Thickness bt{};
            if (SUCCEEDED(border->get_BorderThickness(&bt))) orig->OrigBorderThickness = bt;
        }
        orig->Saved = true;
    }

    if (params.RestoreOriginal)
    {
        if (uiElem && orig && orig->HitTestModified)
        {
            uiElem->put_IsHitTestVisible(orig->OrigIsHitTestVisible);
            orig->HitTestModified = false;
        }
        if (orig && orig->GeometryModified)
        {
            if (rect)
            {
                rect->put_RadiusX(orig->OrigRadiusX);
                rect->put_RadiusY(orig->OrigRadiusY);
            }
            if (border)
            {
                border->put_CornerRadius(orig->OrigCornerRadius);
            }
            if (fe)
            {
                fe->put_Margin(orig->OrigMargin);
            }
            orig->GeometryModified = false;
        }
        if (kind == TargetKind::Fill && orig && orig->BgModified)
        {
            if (shape) shape->put_Fill(orig->OrigFill.Get());
            if (border) border->put_Background(orig->OrigBackground.Get());
            orig->BgModified = false;
        }
        if (uiElem)
        {
            uiElem->put_Opacity(orig ? orig->OrigOpacity : 1.0);
        }
        return;
    }

    bool shouldDisableHitTest =
        (kind == TargetKind::Stroke && params.HideStroke) ||
        (kind == TargetKind::Fill && (params.HideFill || params.BgTintArgb != 0));

    if (uiElem)
    {
        if (shouldDisableHitTest)
        {
            uiElem->put_IsHitTestVisible(FALSE);
            if (orig) orig->HitTestModified = true;
        }
        else if (orig && orig->HitTestModified)
        {
            uiElem->put_IsHitTestVisible(orig->OrigIsHitTestVisible);
            orig->HitTestModified = false;
        }
    }

    if (rect)
    {
        rect->put_RadiusX(0.0);
        rect->put_RadiusY(0.0);
    }
    if (border)
    {
        ABI::Windows::UI::Xaml::CornerRadius cr{ 0.0, 0.0, 0.0, 0.0 };
        border->put_CornerRadius(cr);
    }
    if (fe)
    {
        ABI::Windows::UI::Xaml::Thickness m{ 0.0, 0.0, 0.0, 0.0 };
        fe->put_Margin(m);
    }
    if (orig) orig->GeometryModified = true;

    if (kind == TargetKind::Stroke)
    {
        if (uiElem)
        {
            uiElem->put_Opacity(params.HideStroke ? 0.0 : (orig ? orig->OrigOpacity : 1.0));
        }
        return;
    }

    uint8_t bgA = static_cast<uint8_t>((params.BgTintArgb >> 24) & 0xFFu);

    if (params.HideFill)
    {
        if (orig && orig->BgModified)
        {
            if (shape) shape->put_Fill(orig->OrigFill.Get());
            if (border) border->put_Background(orig->OrigBackground.Get());
            orig->BgModified = false;
        }
        if (uiElem)
        {
            uiElem->put_Opacity(0.0);
        }
    }
    else if (params.BgTintArgb != 0 && bgA > 0)
    {
        uint8_t bgR = static_cast<uint8_t>((params.BgTintArgb >> 16) & 0xFFu);
        uint8_t bgG = static_cast<uint8_t>((params.BgTintArgb >> 8) & 0xFFu);
        uint8_t bgB = static_cast<uint8_t>(params.BgTintArgb & 0xFFu);

        ComPtr<ABI::Windows::UI::Xaml::Media::IBrush> tintBrush;
        HRESULT hrBrush = WinRtDyn::CreateSolidBrush(bgA, bgR, bgG, bgB, &tintBrush);
        if (SUCCEEDED(hrBrush) && tintBrush)
        {
            if (shape) shape->put_Fill(tintBrush.Get());
            if (border) border->put_Background(tintBrush.Get());
            if (orig) orig->BgModified = true;
        }
        if (uiElem)
        {
            double op = static_cast<double>(ClampU32(params.BgOpacityPct, 0, 100)) / 100.0;
            uiElem->put_Opacity(op);
        }
    }
    else
    {
        if (orig && orig->BgModified)
        {
            if (shape) shape->put_Fill(orig->OrigFill.Get());
            if (border) border->put_Background(orig->OrigBackground.Get());
            orig->BgModified = false;
        }
        if (uiElem)
        {
            uiElem->put_Opacity(orig ? orig->OrigOpacity : 1.0);
        }
    }
}

static void ApplyButtonHookOnUiThread(
    const ComPtr<IXamlDiagnostics>& diag,
    InstanceHandle handle,
    IInspectable* insp,
    const std::shared_ptr<ButtonHookState>& hookState,
    bool enableAnim)
{
    if (!insp || !hookState) return;

    ComPtr<ABI::Windows::UI::Xaml::IUIElement> uiElem;
    if (FAILED(insp->QueryInterface(IID_PPV_ARGS(&uiElem))) || !uiElem) return;

    if (enableAnim)
    {
        if (hookState->Hooked) return;

        ComPtr<IXamlDiagnostics> diagEnter = diag;
        auto onEntered = Callback<Implements<
            RuntimeClassFlags<ClassicCom>,
            ABI::Windows::UI::Xaml::Input::IPointerEventHandler,
            FtmBase>>(
            [diagEnter, handle](IInspectable*, ABI::Windows::UI::Xaml::Input::IPointerRoutedEventArgs*) -> HRESULT
            {
                ComPtr<IInspectable> btnInsp;
                if (SUCCEEDED(diagEnter->GetIInspectableFromHandle(handle, &btnInsp)) && btnInsp)
                {
                    AnimateButtonHoverOnUiThread(btnInsp.Get(), true);
                }
                return S_OK;
            });

        ComPtr<IXamlDiagnostics> diagExit = diag;
        auto onExited = Callback<Implements<
            RuntimeClassFlags<ClassicCom>,
            ABI::Windows::UI::Xaml::Input::IPointerEventHandler,
            FtmBase>>(
            [diagExit, handle](IInspectable*, ABI::Windows::UI::Xaml::Input::IPointerRoutedEventArgs*) -> HRESULT
            {
                ComPtr<IInspectable> btnInsp;
                if (SUCCEEDED(diagExit->GetIInspectableFromHandle(handle, &btnInsp)) && btnInsp)
                {
                    AnimateButtonHoverOnUiThread(btnInsp.Get(), false);
                }
                return S_OK;
            });

        EventRegistrationToken tokEnter{};
        EventRegistrationToken tokExit{};
        HRESULT hr1 = uiElem->add_PointerEntered(onEntered.Get(), &tokEnter);
        HRESULT hr2 = uiElem->add_PointerExited(onExited.Get(), &tokExit);
        if (SUCCEEDED(hr1) && SUCCEEDED(hr2))
        {
            hookState->EnteredToken = tokEnter;
            hookState->ExitedToken = tokExit;
            hookState->Hooked = true;

            ComPtr<ABI::Windows::UI::Xaml::IUIElement> targetUi;
            if (ResolveHoverTargetElement(insp, targetUi) && targetUi)
            {
                ABI::Windows::Foundation::Point origin{ 0.5f, 1.0f };
                targetUi->put_RenderTransformOrigin(origin);
            }
        }
        else
        {
            if (SUCCEEDED(hr1)) uiElem->remove_PointerEntered(tokEnter);
            if (SUCCEEDED(hr2)) uiElem->remove_PointerExited(tokExit);
        }
    }
    else
    {
        if (hookState->Hooked)
        {
            uiElem->remove_PointerEntered(hookState->EnteredToken);
            uiElem->remove_PointerExited(hookState->ExitedToken);
            hookState->EnteredToken = EventRegistrationToken{};
            hookState->ExitedToken = EventRegistrationToken{};
            hookState->Hooked = false;
        }

        ComPtr<ABI::Windows::UI::Xaml::IUIElement> targetUi;
        if (ResolveHoverTargetElement(insp, targetUi) && targetUi)
        {
            ComPtr<ABI::Windows::UI::Xaml::Media::ITransform> curTransform;
            if (SUCCEEDED(targetUi->get_RenderTransform(&curTransform)) && curTransform)
            {
                ComPtr<ABI::Windows::UI::Xaml::Media::ICompositeTransform> comp;
                if (SUCCEEDED(curTransform.As(&comp)) && comp)
                {
                    comp->put_ScaleX(1.0);
                    comp->put_ScaleY(1.0);
                    comp->put_TranslateY(0.0);
                }
            }
        }
    }
}

class BinaryEyeTaskbarTap : public RuntimeClass<
    RuntimeClassFlags<ClassicCom>,
    IObjectWithSite,
    ChainInterfaces<IVisualTreeServiceCallback2, IVisualTreeServiceCallback>>
{
public:
    BinaryEyeTaskbarTap()
    {
        g_dllRefCount.fetch_add(1);
    }

    ~BinaryEyeTaskbarTap() override
    {
        ShutdownInternal(false);
        g_dllRefCount.fetch_sub(1);
    }

    HRESULT STDMETHODCALLTYPE SetSite(IUnknown* pUnkSite) override
    {
        if (!pUnkSite)
        {
            ShutdownInternal(true);
            return S_OK;
        }

        ShutdownInternal(false);

        ComPtr<IVisualTreeService3> vts;
        ComPtr<IXamlDiagnostics> diag;
        HRESULT hr = pUnkSite->QueryInterface(IID_PPV_ARGS(&vts));
        if (FAILED(hr)) return hr;
        hr = pUnkSite->QueryInterface(IID_PPV_ARGS(&diag));
        if (FAILED(hr)) return hr;

        {
            std::lock_guard<std::mutex> lock(m_mutex);
            m_site = pUnkSite;
            m_visualTreeService = vts;
            m_xamlDiagnostics = diag;
            m_hideFill = true;
            m_hideStroke = true;
            m_macOsAnim = false;
            m_bgTintArgb = 0;
            m_bgOpacityPct = 100;
            m_lastSequence = 0;
            m_geometryApplied = false;
        }

        OpenIpc();
        ReadInitialStateFromIpc();

        hr = vts->AdviseVisualTreeChange(this);
        if (SUCCEEDED(hr))
        {
            m_advised.store(true);
        }

        StartWatcherThread();
        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE GetSite(REFIID riid, void** ppvSite) override
    {
        if (!ppvSite) return E_POINTER;
        *ppvSite = nullptr;

        ComPtr<IUnknown> siteCopy;
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            siteCopy = m_site;
        }
        if (!siteCopy) return E_FAIL;
        return siteCopy.CopyTo(riid, ppvSite);
    }

    HRESULT STDMETHODCALLTYPE OnVisualTreeChange(
        ParentChildRelation relation,
        VisualElement element,
        VisualMutationType mutationType) override
    {
        if (mutationType == Add)
        {
            std::wstring name = element.Name ? std::wstring(element.Name) : std::wstring();
            std::wstring type = element.Type ? std::wstring(element.Type) : std::wstring();

            bool isFill = (name == L"BackgroundFill");
            bool isStroke = (name == L"BackgroundStroke");

            auto containsAny = [](const std::wstring& s, std::initializer_list<const wchar_t*> patterns) -> bool
            {
                for (const wchar_t* pat : patterns)
                {
                    if (s.find(pat) != std::wstring::npos) return true;
                }
                return false;
            };

            bool isHoverButton = (
                type == L"Taskbar.TaskListButton" ||
                type == L"Taskbar.ExperienceToggleButton" ||
                type == L"Taskbar.SearchBoxButton" ||
                type == L"Taskbar.AugmentedEntryPointButton" ||
                name == L"SearchButton");

            bool skipFillStroke = false;
            bool skipHoverButton = false;

            const auto fillStrokeSkipPatterns = {
                L"HoverFlyoutBackgroundControl",
                L"OverflowFlyoutBackgroundBorder",
                L"HoverFlyoutBackground",
                L"TaskbarThumbnail",
                L"ToolTip",
                L"Popup",
                L"SystemTray",
                L"TrayButton",
                L"TaskListButton",
                L"ExperienceToggleButton",
                L"SearchButton",
                L"TaskViewButton",
                L"OverflowButton",
                L"Flyout",
                L"Preview",
                L"Button"
            };

            const auto hoverSkipPatterns = {
                L"HoverFlyoutBackgroundControl",
                L"OverflowFlyoutBackgroundBorder",
                L"HoverFlyoutBackground",
                L"TaskbarThumbnail",
                L"ToolTip",
                L"Popup",
                L"SystemTray",
                L"TrayButton",
                L"Flyout",
                L"Preview"
            };

            {
                std::lock_guard<std::mutex> lock(m_mutex);
                m_nodes[element.Handle] = NodeMeta{ relation.Parent, name, type };

                if (isFill || isStroke)
                {
                    InstanceHandle cur = relation.Parent;
                    for (int depth = 0; depth < 24 && cur != 0; ++depth)
                    {
                        auto it = m_nodes.find(cur);
                        if (it == m_nodes.end()) break;
                        const std::wstring& pName = it->second.Name;
                        const std::wstring& pType = it->second.Type;
                        if (containsAny(pName, fillStrokeSkipPatterns) || containsAny(pType, fillStrokeSkipPatterns))
                        {
                            skipFillStroke = true;
                            break;
                        }
                        cur = it->second.Parent;
                    }
                }

                if (isHoverButton)
                {
                    if (containsAny(name, hoverSkipPatterns) || containsAny(type, hoverSkipPatterns))
                    {
                        skipHoverButton = true;
                    }

                    InstanceHandle cur = relation.Parent;
                    for (int depth = 0; depth < 24 && cur != 0 && !skipHoverButton; ++depth)
                    {
                        auto it = m_nodes.find(cur);
                        if (it == m_nodes.end()) break;
                        const std::wstring& pName = it->second.Name;
                        const std::wstring& pType = it->second.Type;
                        if (containsAny(pName, hoverSkipPatterns) || containsAny(pType, hoverSkipPatterns))
                        {
                            skipHoverButton = true;
                            break;
                        }
                        cur = it->second.Parent;
                    }
                }
            }

            if (isFill && !skipFillStroke)
            {
                TrackAndApplyElement(element.Handle, TargetKind::Fill);
            }
            else if (isStroke && !skipFillStroke)
            {
                TrackAndApplyElement(element.Handle, TargetKind::Stroke);
            }
            else if (isHoverButton && !skipHoverButton)
            {
                TrackAndApplyButton(element.Handle);
            }
        }
        else if (mutationType == Remove)
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            m_buttons.erase(element.Handle);
            m_nodes.erase(element.Handle);
            m_tracked.erase(element.Handle);
            UpdateTrackedCountsLocked();
        }

        return S_OK;
    }

    HRESULT STDMETHODCALLTYPE OnElementStateChanged(
        InstanceHandle,
        VisualElementState,
        LPCWSTR) override
    {
        return S_OK;
    }

private:
    void OpenIpc()
    {
        if (!m_hMap)
        {
            m_hMap = OpenFileMappingW(FILE_MAP_READ | FILE_MAP_WRITE, FALSE, SHARED_MEM_NAME);
            if (!m_hMap)
            {
                m_hMap = CreateFileMappingW(
                    INVALID_HANDLE_VALUE, nullptr, PAGE_READWRITE,
                    0, sizeof(TaskbarTapSharedState), SHARED_MEM_NAME);
            }
            if (m_hMap)
            {
                m_shared = static_cast<TaskbarTapSharedState*>(
                    MapViewOfFile(m_hMap, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, sizeof(TaskbarTapSharedState)));
            }
        }

        if (!m_hWakeEvent)
        {
            m_hWakeEvent = CreateEventW(nullptr, FALSE, FALSE, WAKE_EVENT_NAME);
        }
    }

    void CloseIpc()
    {
        if (m_shared)
        {
            UnmapViewOfFile(m_shared);
            m_shared = nullptr;
        }
        if (m_hMap)
        {
            CloseHandle(m_hMap);
            m_hMap = nullptr;
        }
        if (m_hWakeEvent)
        {
            CloseHandle(m_hWakeEvent);
            m_hWakeEvent = nullptr;
        }
    }

    void ReadInitialStateFromIpc()
    {
        if (!m_shared) return;
        if (m_shared->Magic == STATE_MAGIC && m_shared->Version == STATE_VERSION)
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            m_hideFill = (m_shared->HideBackgroundFill != 0);
            m_hideStroke = (m_shared->HideBackgroundStroke != 0);
            m_macOsAnim = (m_shared->MacOsAnimEnabled != 0);
            m_bgTintArgb = m_shared->BgTintArgb;
            m_bgOpacityPct = ClampU32(m_shared->BgOpacityPct, 0, 100);
            m_lastSequence = m_shared->Sequence;
            m_ownerPid = m_shared->OwnerPid;
            InterlockedIncrement(reinterpret_cast<volatile LONG*>(&m_shared->TapAliveCounter));
        }
    }

    void UpdateTrackedCountsLocked()
    {
        if (!m_shared || m_shared->Magic != STATE_MAGIC) return;
        uint32_t fills = 0, strokes = 0;
        for (const auto& kv : m_tracked)
        {
            if (kv.second.Kind == TargetKind::Fill) ++fills;
            else if (kv.second.Kind == TargetKind::Stroke) ++strokes;
        }
        m_shared->TrackedFillCount = fills;
        m_shared->TrackedStrokeCount = strokes;
    }

    VisualStyleParams GetCurrentParamsLocked() const
    {
        VisualStyleParams p;
        p.HideFill = m_hideFill;
        p.HideStroke = m_hideStroke;
        p.RestoreOriginal = false;
        p.BgTintArgb = m_bgTintArgb;
        p.BgOpacityPct = m_bgOpacityPct;
        return p;
    }

    void TrackAndApplyElement(InstanceHandle handle, TargetKind kind)
    {
        ComPtr<IXamlDiagnostics> diag;
        VisualStyleParams params;
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            diag = m_xamlDiagnostics;
            params = GetCurrentParamsLocked();
        }
        if (!diag) return;

        ComPtr<IInspectable> insp;
        if (FAILED(diag->GetIInspectableFromHandle(handle, &insp)) || !insp) return;

        ComPtr<ABI::Windows::UI::Xaml::IDependencyObject> depObj;
        if (FAILED(insp.As(&depObj))) return;

        ComPtr<ABI::Windows::UI::Core::ICoreDispatcher> dispatcher;
        depObj->get_Dispatcher(&dispatcher);

        std::shared_ptr<OriginalElementState> origState = std::make_shared<OriginalElementState>();
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            m_tracked[handle] = TrackedElement{ handle, kind, dispatcher, origState };
            m_geometryApplied = true;
            UpdateTrackedCountsLocked();
        }

        ApplyVisualStateOnUiThread(insp.Get(), kind, params, origState);
    }

    void TrackAndApplyButton(InstanceHandle handle)
    {
        ComPtr<IXamlDiagnostics> diag;
        bool animEnabled = false;
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            diag = m_xamlDiagnostics;
            animEnabled = m_macOsAnim;
        }
        if (!diag) return;

        ComPtr<IInspectable> insp;
        if (FAILED(diag->GetIInspectableFromHandle(handle, &insp)) || !insp) return;

        ComPtr<ABI::Windows::UI::Xaml::IDependencyObject> depObj;
        if (FAILED(insp.As(&depObj))) return;

        ComPtr<ABI::Windows::UI::Core::ICoreDispatcher> dispatcher;
        depObj->get_Dispatcher(&dispatcher);

        std::shared_ptr<ButtonHookState> hookState = std::make_shared<ButtonHookState>();
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            m_buttons[handle] = TrackedButton{ handle, dispatcher, hookState };
        }

        if (animEnabled)
        {
            ApplyButtonHookOnUiThread(diag, handle, insp.Get(), hookState, true);
        }
    }

    void ApplyVisualElementsOnly(const VisualStyleParams& params)
    {
        std::vector<TrackedElement> elemSnap;
        ComPtr<IXamlDiagnostics> diag;
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            diag = m_xamlDiagnostics;
            elemSnap.reserve(m_tracked.size());
            for (const auto& kv : m_tracked)
            {
                elemSnap.push_back(kv.second);
            }
        }
        if (!diag) return;

        for (const TrackedElement& item : elemSnap)
        {
            if (item.Dispatcher)
            {
                ComPtr<IXamlDiagnostics> diagCopy = diag;
                InstanceHandle h = item.Handle;
                TargetKind kind = item.Kind;
                VisualStyleParams pCopy = params;
                std::shared_ptr<OriginalElementState> origCopy = item.Orig;

                auto handler = Callback<Implements<
                    RuntimeClassFlags<ClassicCom>,
                    ABI::Windows::UI::Core::IDispatchedHandler,
                    FtmBase>>(
                    [diagCopy, h, kind, pCopy, origCopy]() -> HRESULT
                    {
                        ComPtr<IInspectable> insp;
                        if (SUCCEEDED(diagCopy->GetIInspectableFromHandle(h, &insp)) && insp)
                        {
                            ApplyVisualStateOnUiThread(insp.Get(), kind, pCopy, origCopy);
                        }
                        return S_OK;
                    });

                ComPtr<ABI::Windows::Foundation::IAsyncAction> asyncAction;
                item.Dispatcher->RunAsync(
                    ABI::Windows::UI::Core::CoreDispatcherPriority_Normal,
                    handler.Get(),
                    &asyncAction);
            }
        }
    }

    void ApplyCurrentStateToAllTracked(const VisualStyleParams& params, bool animEnabled)
    {
        ApplyVisualElementsOnly(params);

        std::vector<TrackedButton> btnSnap;
        ComPtr<IXamlDiagnostics> diag;
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            diag = m_xamlDiagnostics;
            btnSnap.reserve(m_buttons.size());
            for (const auto& kv : m_buttons)
            {
                btnSnap.push_back(kv.second);
            }
        }
        if (!diag) return;

        for (const auto& btn : btnSnap)
        {
            if (btn.Dispatcher)
            {
                ComPtr<IXamlDiagnostics> diagCopy = diag;
                InstanceHandle h = btn.Handle;
                std::shared_ptr<ButtonHookState> hookCopy = btn.HookState;

                auto handler = Callback<Implements<
                    RuntimeClassFlags<ClassicCom>,
                    ABI::Windows::UI::Core::IDispatchedHandler,
                    FtmBase>>(
                    [diagCopy, h, hookCopy, animEnabled]() -> HRESULT
                    {
                        ComPtr<IInspectable> insp;
                        if (SUCCEEDED(diagCopy->GetIInspectableFromHandle(h, &insp)) && insp)
                        {
                            ApplyButtonHookOnUiThread(diagCopy, h, insp.Get(), hookCopy, animEnabled);
                        }
                        return S_OK;
                    });

                ComPtr<ABI::Windows::Foundation::IAsyncAction> asyncAction;
                btn.Dispatcher->RunAsync(
                    ABI::Windows::UI::Core::CoreDispatcherPriority_Normal,
                    handler.Get(),
                    &asyncAction);
            }
        }
    }

    void StartWatcherThread()
    {
        if (m_watcherRunning.exchange(true)) return;
        AddRef();
        m_hThread = CreateThread(nullptr, 0, &BinaryEyeTaskbarTap::WatcherThreadProc, this, 0, nullptr);
        if (!m_hThread)
        {
            m_watcherRunning.store(false);
            Release();
        }
    }

    static DWORD WINAPI WatcherThreadProc(LPVOID param)
    {
        BinaryEyeTaskbarTap* self = static_cast<BinaryEyeTaskbarTap*>(param);
        self->WatcherLoop();
        self->Release();
        return 0;
    }

    void WatcherLoop()
    {
        while (m_watcherRunning.load())
        {
            const DWORD waitMs = 1200;
            if (m_hWakeEvent)
            {
                WaitForSingleObject(m_hWakeEvent, waitMs);
            }
            else
            {
                Sleep(500);
            }

            if (!m_watcherRunning.load()) break;

            if (!m_shared)
            {
                OpenIpc();
                if (!m_shared) continue;
            }

            if (m_shared->Magic != STATE_MAGIC || m_shared->Version != STATE_VERSION) continue;

            InterlockedIncrement(reinterpret_cast<volatile LONG*>(&m_shared->TapAliveCounter));

            uint32_t ownerPid = m_shared->OwnerPid;
            bool shutdownReq = (m_shared->ShutdownRequested != 0);
            bool ownerDead = (ownerPid != 0 && !IsProcessStillAlive(ownerPid));

            if (shutdownReq || ownerDead)
            {
                bool changed = false;
                {
                    std::lock_guard<std::mutex> lock(m_mutex);
                    if (m_hideFill || m_hideStroke || m_macOsAnim || m_bgTintArgb != 0 || m_bgOpacityPct != 100 || m_geometryApplied)
                    {
                        m_hideFill = false;
                        m_hideStroke = false;
                        m_macOsAnim = false;
                        m_bgTintArgb = 0;
                        m_bgOpacityPct = 100;
                        m_geometryApplied = false;
                        changed = true;
                    }
                    m_lastSequence = m_shared->Sequence;
                }
                if (changed)
                {
                    VisualStyleParams restoreParams{};
                    restoreParams.RestoreOriginal = true;
                    ApplyCurrentStateToAllTracked(restoreParams, false);
                }
                continue;
            }

            uint32_t seq = m_shared->Sequence;
            bool reqFill = (m_shared->HideBackgroundFill != 0);
            bool reqStroke = (m_shared->HideBackgroundStroke != 0);
            bool reqAnim = (m_shared->MacOsAnimEnabled != 0);
            uint32_t reqBgTint = m_shared->BgTintArgb;
            uint32_t reqBgOpacity = ClampU32(m_shared->BgOpacityPct, 0, 100);

            bool shouldApply = false;
            VisualStyleParams applyParams;
            {
                std::lock_guard<std::mutex> lock(m_mutex);
                if (seq != m_lastSequence ||
                    reqFill != m_hideFill ||
                    reqStroke != m_hideStroke ||
                    reqAnim != m_macOsAnim ||
                    reqBgTint != m_bgTintArgb ||
                    reqBgOpacity != m_bgOpacityPct)
                {
                    m_lastSequence = seq;
                    m_hideFill = reqFill;
                    m_hideStroke = reqStroke;
                    m_macOsAnim = reqAnim;
                    m_bgTintArgb = reqBgTint;
                    m_bgOpacityPct = reqBgOpacity;
                    m_ownerPid = ownerPid;
                    m_geometryApplied = true;
                    applyParams = GetCurrentParamsLocked();
                    shouldApply = true;
                }
                UpdateTrackedCountsLocked();
            }

            if (shouldApply)
            {
                ApplyCurrentStateToAllTracked(applyParams, reqAnim);
            }
        }
    }

    void ShutdownInternal(bool restoreVisuals)
    {
        if (restoreVisuals)
        {
            VisualStyleParams restoreParams{};
            restoreParams.RestoreOriginal = true;
            ApplyCurrentStateToAllTracked(restoreParams, false);
        }

        m_watcherRunning.store(false);
        if (m_hWakeEvent)
        {
            SetEvent(m_hWakeEvent);
        }
        if (m_hThread)
        {
            if (GetCurrentThreadId() != GetThreadId(m_hThread))
            {
                WaitForSingleObject(m_hThread, 500);
            }
            CloseHandle(m_hThread);
            m_hThread = nullptr;
        }

        ComPtr<IVisualTreeService3> vts;
        {
            std::lock_guard<std::mutex> lock(m_mutex);
            vts = m_visualTreeService;
            m_visualTreeService.Reset();
            m_xamlDiagnostics.Reset();
            m_site.Reset();
            m_tracked.clear();
            m_buttons.clear();
            m_nodes.clear();
            m_geometryApplied = false;
        }

        if (vts && m_advised.exchange(false))
        {
            vts->UnadviseVisualTreeChange(this);
        }

        CloseIpc();
    }

private:
    std::mutex m_mutex;
    ComPtr<IUnknown> m_site;
    ComPtr<IVisualTreeService3> m_visualTreeService;
    ComPtr<IXamlDiagnostics> m_xamlDiagnostics;

    std::unordered_map<InstanceHandle, NodeMeta> m_nodes;
    std::unordered_map<InstanceHandle, TrackedElement> m_tracked;
    std::unordered_map<InstanceHandle, TrackedButton> m_buttons;

    std::atomic<bool> m_advised{ false };
    std::atomic<bool> m_watcherRunning{ false };
    HANDLE m_hThread = nullptr;
    HANDLE m_hMap = nullptr;
    HANDLE m_hWakeEvent = nullptr;
    TaskbarTapSharedState* m_shared = nullptr;

    bool m_hideFill = false;
    bool m_hideStroke = false;
    bool m_macOsAnim = false;
    bool m_geometryApplied = false;
    uint32_t m_bgTintArgb = 0;
    uint32_t m_bgOpacityPct = 100;
    uint32_t m_lastSequence = 0;
    uint32_t m_ownerPid = 0;
};

class BinaryEyeClassFactory : public RuntimeClass<RuntimeClassFlags<ClassicCom>, IClassFactory>
{
public:
    BinaryEyeClassFactory()
    {
        g_dllRefCount.fetch_add(1);
    }

    ~BinaryEyeClassFactory() override
    {
        g_dllRefCount.fetch_sub(1);
    }

    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* pUnkOuter, REFIID riid, void** ppvObject) override
    {
        if (!ppvObject) return E_POINTER;
        *ppvObject = nullptr;
        if (pUnkOuter) return CLASS_E_NOAGGREGATION;

        ComPtr<BinaryEyeTaskbarTap> obj = Make<BinaryEyeTaskbarTap>();
        if (!obj) return E_OUTOFMEMORY;
        return obj.CopyTo(riid, ppvObject);
    }

    HRESULT STDMETHODCALLTYPE LockServer(BOOL fLock) override
    {
        if (fLock) g_dllRefCount.fetch_add(1);
        else g_dllRefCount.fetch_sub(1);
        return S_OK;
    }
};

BOOL APIENTRY DllMain(HMODULE hModule, DWORD ul_reason_for_call, LPVOID)
{
    if (ul_reason_for_call == DLL_PROCESS_ATTACH)
    {
        g_tapAuthorSigRef = kTapAuthorSig;
        DisableThreadLibraryCalls(hModule);
    }
    return TRUE;
}

STDAPI DllGetClassObject(REFCLSID rclsid, REFIID riid, LPVOID* ppv)
{
    if (!ppv) return E_POINTER;
    *ppv = nullptr;

    if (!IsEqualCLSID(rclsid, CLSID_BinaryEyeTaskbarTap))
    {
        return CLASS_E_CLASSNOTAVAILABLE;
    }

    ComPtr<BinaryEyeClassFactory> factory = Make<BinaryEyeClassFactory>();
    if (!factory) return E_OUTOFMEMORY;
    return factory.CopyTo(riid, ppv);
}

STDAPI DllCanUnloadNow()
{
    return (g_dllRefCount.load() == 0) ? S_OK : S_FALSE;
}
