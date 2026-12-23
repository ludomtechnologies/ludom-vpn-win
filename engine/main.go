// Ludom VPN's Windows tunnel host. Only the LudomVPN service is managed.
package main

import (
	"bufio"
	"errors"
	"fmt"
	"os"
	"path/filepath"
	"strings"
	"time"

	"golang.org/x/sys/windows"
	"golang.org/x/sys/windows/svc"
	"golang.org/x/sys/windows/svc/mgr"
	"golang.zx2c4.com/wireguard/windows/conf"
	"golang.zx2c4.com/wireguard/windows/tunnel"
)

const serviceName = "WireGuardTunnel$LudomVPN"

func main() {
	if err := run(); err != nil {
		fmt.Fprintln(os.Stderr, "Ludom VPN tunnel operation failed")
		os.Exit(1)
	}
}

func run() error {
	if len(os.Args) != 2 {
		return errors.New("expected one operation")
	}
	exe, err := os.Executable()
	if err != nil {
		return err
	}
	root := filepath.Dir(filepath.Dir(exe))
	cfg := filepath.Join(root, "LudomVPN.conf")
	switch os.Args[1] {
	case "genkey":
		key, err := conf.NewPrivateKey()
		if err != nil {
			return err
		}
		fmt.Println(key.String())
		return nil
	case "pubkey":
		in := bufio.NewScanner(os.Stdin)
		if !in.Scan() {
			return errors.New("missing input")
		}
		key, err := conf.NewPrivateKeyFromString(strings.TrimSpace(in.Text()))
		if err != nil {
			return err
		}
		fmt.Println(key.Public().String())
		return nil
	case "service":
		conf.PresetRootDirectory(root)
		tunnel.UseFixedGUIDInsteadOfDeterministic = true
		return tunnel.Run(cfg)
	case "check", "start":
		dll, err := windows.LoadLibraryEx(filepath.Join(filepath.Dir(exe), "wireguard.dll"), 0, windows.LOAD_LIBRARY_SEARCH_SYSTEM32)
		if err != nil {
			return err
		}
		_, err = windows.GetProcAddress(dll, "WireGuardCreateAdapter")
		windows.FreeLibrary(dll)
		if err != nil {
			return err
		}
		c, err := conf.LoadFromPath(cfg)
		if err != nil {
			return err
		}
		i := c.Interface
		if len(c.Peers) != 1 || i.PreUp != "" || i.PostUp != "" || i.PreDown != "" || i.PostDown != "" {
			return errors.New("unexpected profile")
		}
		if os.Args[1] == "check" {
			return nil
		}
		return start(exe)
	case "stop":
		m, err := mgr.Connect()
		if err != nil {
			return err
		}
		defer m.Disconnect()
		s, err := m.OpenService(serviceName)
		if err != nil {
			return err
		}
		defer s.Close()
		return stop(s)
	}
	return errors.New("unknown operation")
}

func stop(s *mgr.Service) error {
	_, err := s.Control(svc.Stop)
	if err != nil && !errors.Is(err, windows.ERROR_SERVICE_NOT_ACTIVE) {
		return err
	}
	limit := time.Now().Add(15 * time.Second)
	for time.Now().Before(limit) {
		state, err := s.Query()
		if err != nil {
			return err
		}
		if state.State == svc.Stopped {
			return s.Delete()
		}
		time.Sleep(150 * time.Millisecond)
	}
	return errors.New("timeout stopping tunnel")
}

func start(exe string) error {
	m, err := mgr.Connect()
	if err != nil {
		return err
	}
	defer m.Disconnect()
	s, err := m.CreateService(serviceName, exe, mgr.Config{
		DisplayName:  "Ludom VPN Tunnel",
		ServiceType:  windows.SERVICE_WIN32_OWN_PROCESS,
		StartType:    mgr.StartAutomatic,
		ErrorControl: mgr.ErrorNormal,
		Dependencies: []string{"Nsi", "TcpIp"},
		SidType:      windows.SERVICE_SID_TYPE_UNRESTRICTED,
	}, "service")
	if err != nil {
		return err
	}
	defer s.Close()
	if err = s.Start(); err != nil {
		s.Delete()
		return err
	}
	deadline := time.Now().Add(35 * time.Second)
	for time.Now().Before(deadline) {
		state, err := s.Query()
		if err != nil {
			break
		}
		if state.State == svc.Running {
			return nil
		}
		if state.State == svc.Stopped {
			break
		}
		time.Sleep(200 * time.Millisecond)
	}
	stop(s)
	return errors.New("tunnel could not start")
}
