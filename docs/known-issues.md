# Known issues

| Issue | Workaround | Status |
|---|---|---|
| An item larger than the Recycle Bin quota cannot be recycled. Windows prompts, and a Yes destroys it permanently. | Restore from the bin is not possible after that; remove such an item by hand if it matters. | Limit |
| The shell reports success without saying whether an item was recycled or destroyed, so after the call a missing path is shown as Recycled. | Check the Recycle Bin itself. | Limit |
| Restart Explorer closes every open File Explorer window. | Windows starts the shell again; the page reports failure if it did not come back. | Limit |
| Purge looks six folders deep and knows the common build folders only. | Point it at the folder that holds the projects. | Limit |
| Store apps are removed in Windows Settings, so the list stays stale until a refresh. | Remove the app there, then press F5 on Apps. | Limit |
| The AI recovery copy stops at 2 GB. | Anything past the cap stays where it is and is not recycled. | Limit |
| The app ships English and Arabic only. | Ask for another language. | Limit |
