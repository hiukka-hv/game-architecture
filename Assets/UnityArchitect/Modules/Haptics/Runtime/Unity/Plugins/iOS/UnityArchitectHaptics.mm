// Plays a haptic pattern with the iOS system feedback generators. Called from NativeHaptics on the main thread;
// the values match UnityArchitect.Systems.Haptics.HapticPattern. Generators are created once and kept.
#import <UIKit/UIKit.h>

static UISelectionFeedbackGenerator *UnityArchitectSelection;
static UIImpactFeedbackGenerator *UnityArchitectImpacts[3];
static UINotificationFeedbackGenerator *UnityArchitectNotification;

static UIImpactFeedbackGenerator *UnityArchitectImpact(int index, UIImpactFeedbackStyle style)
{
    if (UnityArchitectImpacts[index] == nil)
    {
        UnityArchitectImpacts[index] = [[UIImpactFeedbackGenerator alloc] initWithStyle:style];
    }

    return UnityArchitectImpacts[index];
}

static UINotificationFeedbackGenerator *UnityArchitectNotifier(void)
{
    if (UnityArchitectNotification == nil)
    {
        UnityArchitectNotification = [[UINotificationFeedbackGenerator alloc] init];
    }

    return UnityArchitectNotification;
}

extern "C" void UnityArchitectHapticsPlay(int pattern)
{
    switch (pattern)
    {
        case 0:
            if (UnityArchitectSelection == nil)
            {
                UnityArchitectSelection = [[UISelectionFeedbackGenerator alloc] init];
            }
            [UnityArchitectSelection selectionChanged];
            break;
        case 1:
            [UnityArchitectImpact(0, UIImpactFeedbackStyleLight) impactOccurred];
            break;
        case 2:
            [UnityArchitectImpact(1, UIImpactFeedbackStyleMedium) impactOccurred];
            break;
        case 3:
            [UnityArchitectImpact(2, UIImpactFeedbackStyleHeavy) impactOccurred];
            break;
        case 4:
            [UnityArchitectNotifier() notificationOccurred:UINotificationFeedbackTypeSuccess];
            break;
        case 5:
            [UnityArchitectNotifier() notificationOccurred:UINotificationFeedbackTypeWarning];
            break;
        case 6:
            [UnityArchitectNotifier() notificationOccurred:UINotificationFeedbackTypeError];
            break;
        default:
            break;
    }
}
