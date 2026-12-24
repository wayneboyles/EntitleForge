export default {
  iconLinks: [
    {
      icon: 'github',
      href: 'https://github.com/wayneboyles/EntitleForge',
      title: 'EntitleForge on GitHub'
    }
  ],
  configureHljs: hljs => {
    // highlight.js has no Razor grammar; the HTML one reads well for components.
    hljs.registerAliases(['razor'], { languageName: 'xml' })
  }
}
