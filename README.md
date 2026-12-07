# WaebsSpinner

A WPF wheel spinner with editable options, rainbow-colored slices, a countdown, and a decelerating spin animation.

## Use

- The initial wheel starts with the sample options. Use the **+** button in the left-side tab list to create additional independent spinner tabs; new tabs start with an empty options list.
- Select a tab and choose **Undock** to open its wheel in a separate window. Use **Dock back to tabs**, the sidebar dock button, or close the floating window to return it to the tab list.
- Select the pencil icon beside a tab name to rename it, then use the save icon or press Enter. Press Escape to cancel.
- Paste a WheelDecide URL into the field at the top of a wheel tab and choose **Import wheel**. Numbered `cN` parameters replace the wheel's options in numeric order, and a valid `time` parameter sets that wheel's timer.
- Set the spin duration in seconds (greater than 0 and up to 600).
- Choose **SPIN THE WHEEL**. The selected option stops beneath the pointer and stays visible on the wheel until you press **SPIN THE WHEEL** again; that next press removes the previous winner before starting the next spin.
- Choose **Reset wheel** to restore all options currently configured on the wheel, including winners from previous spins. Options manually removed using **Remove** are deleted from the configured set.

The app starts with the sample options from the linked WheelDecide example.
