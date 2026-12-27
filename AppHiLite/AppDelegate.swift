import AppKit
import ApplicationServices

@main
@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate {
    private let monitor = HoverMonitor()
    private var status: NSStatusItem!
    private var enabled = true
    private var trusted: Bool?
    private let colorKey = "highlightColor"
    private let toggle = NSMenuItem(title: "Highlight on Hover", action: #selector(toggleHover), keyEquivalent: "")
    private let access = NSMenuItem(title: "Enable Accessibility…", action: #selector(requestAccess), keyEquivalent: "")
    private var setup: NSAlert?

    static func main() {
        let app = NSApplication.shared
        let delegate = AppDelegate()
        app.delegate = delegate
        withExtendedLifetime(delegate) { app.run() }
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        status = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        status.button?.image = NSImage(systemSymbolName: "macwindow.on.rectangle",
                                       accessibilityDescription: "AppHiLite")
        let menu = NSMenu()
        menu.autoenablesItems = false
        toggle.target = self
        access.target = self
        let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? ""
        menu.addItem(withTitle: "AppHiLite Beta \(version)", action: nil, keyEquivalent: "").isEnabled = false
        menu.addItem(toggle)
        let colors = NSMenu(title: "Highlight Color")
        monitor.color = UserDefaults.standard.string(forKey: colorKey).flatMap(HighlightColor.init(rawValue:)) ?? .red
        for color in HighlightColor.allCases {
            let item = colors.addItem(withTitle: color.rawValue.capitalized,
                                      action: #selector(selectColor(_:)), keyEquivalent: "")
            item.target = self
            item.representedObject = color.rawValue
            item.state = color == monitor.color ? .on : .off
        }
        menu.addItem(withTitle: colors.title, action: nil, keyEquivalent: "").submenu = colors
        menu.addItem(access)
        menu.addItem(.separator())
        menu.addItem(withTitle: "Quit AppHiLite", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        status.menu = menu
        checkAccess()
        Timer.scheduledTimer(timeInterval: 2, target: self, selector: #selector(checkAccess),
                             userInfo: nil, repeats: true)
        if trusted == false { showSetup() }
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if trusted == false { showSetup() }
        return true
    }

    private func showSetup() {
        if let setup {
            setup.window.makeKeyAndOrderFront(nil)
            return
        }
        let alert = NSAlert()
        alert.icon = NSApp.applicationIconImage
        alert.messageText = "Find windows with AppHiLite"
        alert.informativeText = """
        Allow Accessibility so AppHiLite can tell which Dock icon is under your pointer.

        Turn on AppHiLite in Privacy & Security → Accessibility. If it's already on, remove the old entry with the minus button and add this copy with the plus button.

        Highlighting starts automatically once macOS grants access.
        """
        alert.addButton(withTitle: "Open System Settings")
        alert.addButton(withTitle: "Later")
        setup = alert
        alert.layout()
        alert.window.center()
        NSApp.activate(ignoringOtherApps: true)
        alert.window.makeKeyAndOrderFront(nil)
        alert.buttons[0].target = self
        alert.buttons[0].action = #selector(requestAccess)
        alert.buttons[1].target = self
        alert.buttons[1].action = #selector(dismissSetup)
    }

    @objc private func dismissSetup() {
        setup?.window.orderOut(nil)
        setup = nil
    }

    @objc private func requestAccess() {
        dismissSetup()
        let options = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true]
        if !AXIsProcessTrustedWithOptions(options as CFDictionary),
           let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility") {
            NSWorkspace.shared.open(url)
        }
        checkAccess()
    }

    @objc private func checkAccess() {
        let allowed = AXIsProcessTrusted()
        guard trusted != allowed else { return }
        trusted = allowed
        if allowed { dismissSetup() }
        access.isHidden = allowed
        toggle.isEnabled = allowed
        updateMonitoring()
    }

    @objc private func toggleHover() {
        enabled.toggle()
        updateMonitoring()
    }

    @objc private func selectColor(_ sender: NSMenuItem) {
        guard let value = sender.representedObject as? String, let color = HighlightColor(rawValue: value) else { return }
        monitor.color = color
        UserDefaults.standard.set(value, forKey: colorKey)
        for item in sender.menu?.items ?? [] {
            item.state = item === sender ? .on : .off
        }
    }

    private func updateMonitoring() {
        let active = enabled && trusted == true
        toggle.state = active ? .on : .off
        status.button?.toolTip = trusted != true ? "AppHiLite needs Accessibility access" :
            (active ? "AppHiLite" : "AppHiLite paused")
        if active { monitor.start() } else { monitor.stop() }
    }
}
