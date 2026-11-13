#include <iostream>
#include <memory>
#include <cstring>
#include <vector>
#include <thread>
#include <chrono>
#include <libcamera/libcamera.h>

class CameraSession {
public:
    CameraSession() : cm_(std::make_unique<libcamera::CameraManager>()) {}

    ~CameraSession() {
        close();
    }

    bool initialize() {
        int ret = cm_->start();
        if (ret) {
            std::cerr << "Failed to start camera manager: " << std::strerror(-ret) << std::endl;
            return false;
        }
        return true;
    }

    bool open() {
        auto rawCameras = cm_->cameras();
        if (rawCameras.empty()) {
            std::cerr << "No cameras found." << std::endl;
            return false;
        }

        camera_ = rawCameras[0];
        if (camera_->acquire()) {
            std::cerr << "Failed to acquire camera." << std::endl;
            return false;
        }

        auto config = camera_->generateConfiguration({ libcamera::StreamRole::StillCapture });
        if (!config || config->empty()) {
            std::cerr << "Failed to generate configuration." << std::endl;
            camera_->release();
            return false;
        }

        config->validate();
        if (camera_->configure(config.get()) < 0) {
            std::cerr << "Failed to configure camera." << std::endl;
            camera_->release();
            return false;
        }

        allocator_ = std::make_unique<libcamera::FrameBufferAllocator>(camera_);
        stream_ = config->at(0).stream();
        if (allocator_->allocate(stream_) < 0) {
            std::cerr << "Failed to allocate frame buffers." << std::endl;
            camera_->release();
            return false;
        }

        // Connect using the object pointer and member function
        camera_->requestCompleted.connect(this, &CameraSession::requestComplete);

        if (camera_->start() < 0) {
            std::cerr << "Failed to start camera." << std::endl;
            close();
            return false;
        }

        std::cout << "Camera opened and ready for continuous capture." << std::endl;
        return true;
    }

    bool takePhoto(int photoIndex) {
        const auto& buffers = allocator_->buffers(stream_);
        if (buffers.empty()) return false;

        std::unique_ptr<libcamera::Request> request = camera_->createRequest();
        if (!request || request->addBuffer(stream_, buffers[0].get()) < 0) {
            std::cerr << "Failed to create request for photo " << photoIndex << std::endl;
            return false;
        }

        frameCaptured_ = false;

        if (camera_->queueRequest(request.get()) < 0) {
            std::cerr << "Failed to queue request for photo " << photoIndex << std::endl;
            return false;
        }

        for (int i = 0; i < 30; ++i) {
            if (frameCaptured_) break;
            std::this_thread::sleep_for(std::chrono::milliseconds(100));
        }

        if (!frameCaptured_) {
            std::cerr << "Timeout waiting for photo " << photoIndex << std::endl;
            return false;
        }

        std::cout << "Successfully captured photo #" << photoIndex << std::endl;
        return true;
    }

    void close() {
        if (camera_) {
            camera_->stop();
            camera_->requestCompleted.disconnect(this, &CameraSession::requestComplete);

            if (allocator_ && stream_) {
                allocator_->free(stream_);
            }
            allocator_.reset();
            camera_->release();
            camera_.reset();
        }

        if (cm_) {
            cm_->stop();
        }
    }

private:
    // Dedicated member function to handle the signal callback
    void requestComplete(libcamera::Request* request) {
        if (request->status() == libcamera::Request::RequestComplete) {
            frameCaptured_ = true;
        }
    }

    std::unique_ptr<libcamera::CameraManager> cm_;
    std::shared_ptr<libcamera::Camera> camera_;
    std::unique_ptr<libcamera::FrameBufferAllocator> allocator_;
    libcamera::Stream* stream_ = nullptr;
    bool frameCaptured_ = false;
};

int main() {
    CameraSession session;

    if (!session.initialize() || !session.open()) {
        return EXIT_FAILURE;
    }

    int totalPhotos = 5;
    for (int i = 1; i <= totalPhotos; ++i) {
        std::cout << "\nTaking photo " << i << " of " << totalPhotos << "..." << std::endl;
        if (!session.takePhoto(i)) {
            std::cerr << "Failed on photo " << i << std::endl;
            break;
        }
    }

    session.close();
    std::cout << "\nMulti-photo capture session completed successfully!" << std::endl;
    return EXIT_SUCCESS;
}